using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class EventPollRepository(IDbContextFactory<ApplicationDbContext> dbContextFactory) : IEventPollRepository
{
    private static IQueryable<EventPoll> WithDetails(ApplicationDbContext context) =>
        context.EventPoll
            .AsNoTracking()
            .Include(p => p.Creator)
            .Include(p => p.RequiredRoles)
            .Include(p => p.Options)
                .ThenInclude(o => o.Votes)
                    .ThenInclude(v => v.User)
            .AsSplitQuery();

    private static IQueryable<EventPoll> Visible(IQueryable<EventPoll> query, IList<string>? userRoles, bool isAdmin) =>
        isAdmin
            ? query
            : query.Where(p => !p.RequiredRoles.Any() ||
                               (userRoles != null && p.RequiredRoles.Any(r => userRoles.Contains(r.Name!))));

    public async Task<IList<EventPoll>> GetAll(int skip, int take, IList<string>? userRoles, bool isAdmin)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();

        return await Visible(WithDetails(context), userRoles, isAdmin)
            .OrderBy(p => p.ClosedOn == null ? 0 : 1)
            .ThenByDescending(p => p.CreatedOn)
            .ThenBy(p => p.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync();
    }

    public async Task<int> GetCount(IList<string>? userRoles, bool isAdmin)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await Visible(context.EventPoll, userRoles, isAdmin).CountAsync();
    }

    public async Task<EventPoll?> GetById(Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await WithDetails(context).FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task Add(EventPoll poll)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();

        // The roles were loaded by another context: attach them so only the join rows are inserted.
        foreach (var role in poll.RequiredRoles)
        {
            context.Attach(role);
        }

        await context.EventPoll.AddAsync(poll);
        await context.SaveChangesAsync();
    }

    public async Task Update(EventPoll poll)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();

        var existing = await context.EventPoll
            .Include(p => p.RequiredRoles)
            .Include(p => p.Options)
            .AsSplitQuery()
            .SingleOrDefaultAsync(p => p.Id == poll.Id)
            ?? throw new NotFoundException("Poll not found");

        existing.Title = poll.Title;
        existing.Description = poll.Description;
        existing.Deadline = poll.Deadline;
        existing.ReminderSentOn = poll.ReminderSentOn;

        var roleNames = poll.RequiredRoles.Select(r => r.Name).ToList();
        var roles = await context.Roles.Where(r => roleNames.Contains(r.Name)).ToListAsync();
        existing.RequiredRoles.Clear();
        foreach (var role in roles)
        {
            existing.RequiredRoles.Add(role);
        }

        var incoming = poll.Options.ToDictionary(o => o.Id);
        foreach (var option in existing.Options.Where(o => !incoming.ContainsKey(o.Id)).ToList())
        {
            context.EventPollOption.Remove(option);
        }
        foreach (var option in poll.Options)
        {
            var current = existing.Options.FirstOrDefault(o => o.Id == option.Id);
            if (current == null)
            {
                context.EventPollOption.Add(new EventPollOption
                {
                    Id = option.Id,
                    PollId = existing.Id,
                    StartDateTime = option.StartDateTime,
                    EndDateTime = option.EndDateTime
                });
                continue;
            }
            current.StartDateTime = option.StartDateTime;
            current.EndDateTime = option.EndDateTime;
        }

        await context.SaveChangesAsync();
    }

    public async Task Delete(Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var poll = await context.EventPoll
            .Include(p => p.Options)
                .ThenInclude(o => o.Votes)
            .AsSplitQuery()
            .SingleOrDefaultAsync(p => p.Id == id);
        if (poll == null)
            return;

        context.EventPoll.Remove(poll);
        await context.SaveChangesAsync();
    }

    public async Task SetVote(Guid optionId, string userId, EventPollAnswer answer, DateTime now)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var vote = await context.EventPollVote.FindAsync(optionId, userId);
        if (vote == null)
        {
            context.EventPollVote.Add(new EventPollVote { OptionId = optionId, UserId = userId, Answer = answer, UpdatedOn = now });
        }
        else
        {
            vote.Answer = answer;
            vote.UpdatedOn = now;
        }

        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException) when (vote == null)
        {
            // Two answers at once (a double tap): the other insert won; store this answer over it.
            await using var retry = await dbContextFactory.CreateDbContextAsync();
            await retry.EventPollVote
                .Where(v => v.OptionId == optionId && v.UserId == userId)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.Answer, answer).SetProperty(v => v.UpdatedOn, now));
        }
    }

    public async Task Close(Guid id, Guid chosenOptionId, DateTime closedOn)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.EventPoll
            .Where(p => p.Id == id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.ClosedOn, closedOn)
                .SetProperty(p => p.ChosenOptionId, chosenOptionId));
    }

    public async Task LinkEvent(Guid id, Guid eventId)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.EventPoll
            .Where(p => p.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.EventId, eventId));
    }

    public async Task<IList<EventPoll>> GetDueForReminder(DateTime from, DateTime to)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.EventPoll
            .AsNoTracking()
            .Include(p => p.RequiredRoles)
            .Include(p => p.Options)
                .ThenInclude(o => o.Votes)
            .AsSplitQuery()
            .Where(p => p.ClosedOn == null && p.ReminderSentOn == null && p.Deadline >= from && p.Deadline < to)
            .OrderBy(p => p.Deadline)
            .ToListAsync();
    }

    public async Task MarkReminderSent(Guid id, DateTime sentOn)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.EventPoll
            .Where(p => p.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.ReminderSentOn, sentOn));
    }
}
