using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class EventRepository(IDbContextFactory<ApplicationDbContext> dbContextFactory) : IEventRepository
{
    public async Task<IList<Event>> GetAll(int skip = 0, int take = 15, bool futureOnly = false, IList<string>? userRoles = null, bool isAdmin = false, string? requiredRole = null)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();

        var query = context.Event
            .Include(e => e.Creator)
            .Include(e => e.Organisers)
                .ThenInclude(o => o.User)
            .Include(e => e.Image)
            .Include(e => e.RequiredRoles)
            .Include(e => e.Responses)
                .ThenInclude(r => r.User)
            .AsSplitQuery()
            .AsQueryable();

        var now = DateTime.UtcNow;
        if (futureOnly)
        {
            query = query.Where(e => e.EndDateTime >= now);
        }

        // The role filter always applies: requiredRole only narrows within what the user may see.
        if (!isAdmin)
        {
            query = query.Where(e => !e.RequiredRoles.Any() ||
                                     (userRoles != null && e.RequiredRoles.Any(r => userRoles.Contains(r.Name!))));
        }

        if (!string.IsNullOrEmpty(requiredRole))
        {
            query = query.Where(e => e.RequiredRoles.Any(r => r.Name == requiredRole));
        }

        return await query
            .OrderBy(e => e.EndDateTime < now ? 1 : 0) // Groups: Active (0) first
            .ThenBy(e => e.EndDateTime < now ? DateTime.MinValue : e.StartDateTime) // Active: ASC, Past: pinned to Min
            .ThenByDescending(e => e.StartDateTime) // Past: DESC
            .ThenBy(e => e.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync();
    }

    public async Task<IList<Event>> GetRunningBetween(DateTime endsAfter, DateTime startsBefore, IList<string>? userRoles, bool isAdmin)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();

        var query = context.Event
            .AsNoTracking()
            .Include(e => e.Creator)
            .Include(e => e.Organisers)
                .ThenInclude(o => o.User)
            .Include(e => e.Image)
            .Include(e => e.RequiredRoles)
            .Include(e => e.Responses)
                .ThenInclude(r => r.User)
            .AsSplitQuery()
            .Where(e => e.EndDateTime >= endsAfter && e.StartDateTime < startsBefore);

        if (!isAdmin)
        {
            query = query.Where(e => !e.RequiredRoles.Any() ||
                                     (userRoles != null && e.RequiredRoles.Any(r => userRoles.Contains(r.Name!))));
        }

        return await query
            .OrderBy(e => e.StartDateTime)
            .ThenBy(e => e.Id)
            .ToListAsync();
    }

    public async Task<IList<Event>> Search(string term, int take, IList<string>? userRoles, bool isAdmin)
    {
        var lower = term.ToLowerInvariant();
        await using var context = await dbContextFactory.CreateDbContextAsync();

        var query = context.Event
            .AsNoTracking()
            .Where(e => e.Title.ToLower().Contains(lower)
                        || (e.LocationName != null && e.LocationName.ToLower().Contains(lower)));

        if (!isAdmin)
        {
            query = query.Where(e => !e.RequiredRoles.Any() ||
                                     (userRoles != null && e.RequiredRoles.Any(r => userRoles.Contains(r.Name!))));
        }

        var now = DateTime.UtcNow;
        return await query
            .OrderBy(e => e.EndDateTime < now ? 1 : 0) // upcoming and running first
            .ThenBy(e => e.EndDateTime < now ? DateTime.MinValue : e.StartDateTime) // those: soonest first
            .ThenByDescending(e => e.StartDateTime) // past: latest first
            .ThenBy(e => e.Id)
            .Take(take)
            .ToListAsync();
    }

    public async Task<IList<Event>> GetForCalendar(DateTime endsAfter, IList<string>? userRoles, bool isAdmin)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();

        var query = context.Event
            .AsNoTracking()
            .Include(e => e.Responses)
            .Where(e => e.EndDateTime >= endsAfter);

        if (!isAdmin)
        {
            query = query.Where(e => !e.RequiredRoles.Any() ||
                                     (userRoles != null && e.RequiredRoles.Any(r => userRoles.Contains(r.Name!))));
        }

        return await query
            .OrderBy(e => e.StartDateTime)
            .ToListAsync();
    }

    public async Task<int> GetCount(bool futureOnly = false, IList<string>? userRoles = null, bool isAdmin = false, string? requiredRole = null)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();

        var query = context.Event.AsQueryable();
        if (futureOnly)
        {
            query = query.Where(e => e.EndDateTime >= DateTime.UtcNow);
        }

        // The role filter always applies: requiredRole only narrows within what the user may see.
        if (!isAdmin)
        {
            query = query.Where(e => !e.RequiredRoles.Any() ||
                                     (userRoles != null && e.RequiredRoles.Any(r => userRoles.Contains(r.Name!))));
        }

        if (!string.IsNullOrEmpty(requiredRole))
        {
            query = query.Where(e => e.RequiredRoles.Any(r => r.Name == requiredRole));
        }

        return await query.CountAsync();
    }

    public async Task<Event?> GetById(Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();

        return await context.Event
            .AsNoTracking()
            .Include(e => e.Creator)
            .Include(e => e.Organisers)
                .ThenInclude(o => o.User)
            .Include(e => e.Image)
            .Include(e => e.RequiredRoles)
            .Include(e => e.Responses)
                .ThenInclude(r => r.User)
            .AsSplitQuery()
            .FirstOrDefaultAsync(e => e.Id == id);
    }

    public async Task Add(Event entity)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();

        // The required roles were loaded by another context; attach them as existing rows so
        // only the join entries are inserted, not the roles themselves.
        foreach (var role in entity.RequiredRoles)
        {
            context.Attach(role);
        }

        await context.Event.AddAsync(entity);
        await context.SaveChangesAsync();
    }

    public async Task Update(Event entity)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();

        var existing = await context.Event
            .Include(e => e.Image)
            .Include(e => e.RequiredRoles)
            .Include(e => e.Organisers)
            .AsSplitQuery()
            .SingleOrDefaultAsync(e => e.Id == entity.Id);

        if (existing == null)
            throw new InvalidOperationException($"Event {entity.Id} could not be found for update.");

        existing.Title = entity.Title;
        existing.Description = entity.Description;
        existing.StartDateTime = entity.StartDateTime;
        existing.EndDateTime = entity.EndDateTime;
        existing.LocationName = entity.LocationName;
        existing.Latitude = entity.Latitude;
        existing.Longitude = entity.Longitude;
        existing.ResponseDeadline = entity.ResponseDeadline;
        existing.MaxAttendees = entity.MaxAttendees;

        var incomingRoles = entity.RequiredRoles ?? [];
        existing.RequiredRoles.Clear();

        if (incomingRoles.Count > 0)
        {
            foreach (var role in incomingRoles.Where(role => role != null))
            {
                var trackedRole = await context.Roles
                    .FirstOrDefaultAsync(r => r.Id == role.Id || r.Name == role.Name);

                if (trackedRole != null)
                {
                    existing.RequiredRoles.Add(trackedRole);
                    continue;
                }

                existing.RequiredRoles.Add(role);
            }
        }

        SyncOrganisers(existing, entity.Organisers.Select(o => o.UserId));

        await context.SaveChangesAsync();
    }

    /// <summary>Makes the tracked event's co-organisers exactly <paramref name="userIds"/>, keeping rows that stay.</summary>
    private static void SyncOrganisers(Event existing, IEnumerable<string> userIds)
    {
        var wanted = userIds.ToHashSet(StringComparer.Ordinal);

        foreach (var organiser in existing.Organisers.Where(o => !wanted.Contains(o.UserId)).ToList())
        {
            existing.Organisers.Remove(organiser);
        }

        foreach (var userId in wanted.Where(id => existing.Organisers.All(o => o.UserId != id)))
        {
            existing.Organisers.Add(new EventOrganiser { EventId = existing.Id, UserId = userId });
        }
    }

    public async Task UpdateImage(Guid eventId, EventImage image)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();

        var existingEvent = await context.Event
            .Include(e => e.Image)
            .SingleOrDefaultAsync(e => e.Id == eventId);

        if (existingEvent == null)
            throw new InvalidOperationException($"Event {eventId} could not be found for image update.");

        if (existingEvent.Image is null)
        {
            image.Event = existingEvent;
            existingEvent.Image = image;
            context.EventImage.Add(image);
        }
        else
        {
            var existingImage = existingEvent.Image;
            var replacementImage = new EventImage
            {
                FileName = image.FileName,
                Uri = image.Uri,
                ContentType = image.ContentType,
                CreatedOn = image.CreatedOn == default ? DateTime.UtcNow : image.CreatedOn,
                Event = existingEvent
            };

            existingEvent.Image = replacementImage;
            context.EventImage.Add(replacementImage);

            if (existingImage.Id != Guid.Empty)
            {
                context.EventImage.Remove(existingImage);
            }
        }

        await context.SaveChangesAsync();
    }

    public async Task Delete(Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var entity = await context.Event.FindAsync(id);
        if (entity != null)
        {
            context.Event.Remove(entity);
            await context.SaveChangesAsync();
        }
    }

    public async Task<EventResponse?> GetResponse(Guid eventId, string userId)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.EventResponse
            .FirstOrDefaultAsync(r => r.EventId == eventId && r.UserId == userId);
    }

    public async Task AddResponse(EventResponse response)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.EventResponse.AddAsync(response);
        await context.SaveChangesAsync();
    }

    public async Task UpdateResponse(EventResponse response)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        context.EventResponse.Update(response);
        await context.SaveChangesAsync();
    }

    public async Task DeleteResponse(EventResponse response)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        context.EventResponse.Remove(response);
        await context.SaveChangesAsync();
    }

    public async Task<IList<Event>> GetDueForReminder(DateTime from, DateTime to)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.Event
            .Include(e => e.Responses)
            .Include(e => e.RequiredRoles)
            .AsSplitQuery()
            .Where(e => e.ReminderSentOn == null && e.StartDateTime >= from && e.StartDateTime < to)
            .OrderBy(e => e.StartDateTime)
            .ToListAsync();
    }

    public async Task MarkReminderSent(Guid eventId, DateTime sentOn)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.Event
            .Where(e => e.Id == eventId)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.ReminderSentOn, sentOn));
    }

    public async Task<IList<Guid>> GetHiddenIds(IList<string>? userRoles, bool isAdmin)
    {
        if (isAdmin)
            return [];

        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.Event
            .Where(e => e.RequiredRoles.Any() &&
                        !(userRoles != null && e.RequiredRoles.Any(r => userRoles.Contains(r.Name!))))
            .Select(e => e.Id)
            .ToListAsync();
    }
}
