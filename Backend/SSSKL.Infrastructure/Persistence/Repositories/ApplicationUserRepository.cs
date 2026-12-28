using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class ApplicationUserRepository(
    IDbContextFactory<ApplicationDbContext> dbContextFactory) : IApplicationUserRepository
{
    public async Task<int> GetCount()
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await GetConsumerUsersQuery(context).CountAsync();
    }

    public async Task<int> GetCountAll()
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.Users.CountAsync();
    }

    public async Task<ApplicationUser?> FindById(string id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.Users.FindAsync(id);
    }

    public async Task<ApplicationUser?> FindByCalendarFeedToken(string token)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.CalendarFeedToken == token);
    }

    public async Task SetCalendarFeedToken(string userId, string token)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var updated = await context.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.CalendarFeedToken, token));
        if (updated == 0) throw new NotFoundException("ApplicationUser not found");
    }

    public async Task<IList<string>> GetUnconfirmedIdsWithoutHistory(DateTime createdBefore)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await WithoutHistory(context, context.Users.Where(u => !u.EmailConfirmed && u.CreatedOn < createdBefore))
            .Select(u => u.Id)
            .ToListAsync();
    }

    public async Task<bool> HasHistory(string userId)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        if (!await context.Users.AnyAsync(u => u.Id == userId))
            throw new NotFoundException("ApplicationUser not found");
        return !await WithoutHistory(context, context.Users.Where(u => u.Id == userId)).AnyAsync();
    }

    /// <summary>Users without saldo, orders, top-ups, transfers, order corrections, quotes or events: safe to delete.</summary>
    private static IQueryable<ApplicationUser> WithoutHistory(ApplicationDbContext context, IQueryable<ApplicationUser> users) =>
        users
            .Where(u => u.Saldo == 0)
            .Where(u => !context.Order.Any(o => o.User.Id == u.Id || o.PlacedById == u.Id))
            .Where(u => !context.TopUp.Any(t => t.User.Id == u.Id))
            .Where(u => !context.SaldoTransfer.Any(t => t.SenderId == u.Id || t.RecipientId == u.Id))
            .Where(u => !context.OrderCorrection.Any(c => c.UserId == u.Id || c.HandledById == u.Id))
            // Restricted foreign keys: deleting these users would fail anyway.
            .Where(u => !context.Quote.Any(q => q.CreatedById == u.Id))
            .Where(u => !context.QuoteAuthor.Any(a => a.ApplicationUserId == u.Id))
            .Where(u => !context.Event.Any(e => e.CreatorId == u.Id));

    public async Task SetOnboardingDismissed(string userId, DateTime dismissedOn)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var updated = await context.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.OnboardingDismissedOn, dismissedOn));
        if (updated == 0) throw new NotFoundException("ApplicationUser not found");
    }

    public async Task SetFeatureTourSeen(string userId, DateTime seenOn)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var updated = await context.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.FeatureTourSeenOn, seenOn));
        if (updated == 0) throw new NotFoundException("ApplicationUser not found");
    }

    public async Task<IList<string>> GetAllIds()
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.Users.Select(u => u.Id).ToListAsync();
    }

    public async Task<IList<string>> GetIdsWithProfilePicture()
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.Users.Where(u => u.ProfileImageId != null).Select(u => u.Id).ToListAsync();
    }

    public async Task<ApplicationUser> GetById(string id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var entry = await context.Users.FindAsync(id);
        if (entry != null)
        {
            return entry;
        }

        throw new NotFoundException("ApplicationUser not found");
    }
    
    public async Task<ApplicationUser> GetByUsername(string username)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var entry = await context.Users
            .Where(x => x.UserName == username)
            .FirstOrDefaultAsync();
        if (entry != null)
        {
            return entry;
        }

        throw new NotFoundException("ApplicationUser not found");
    }
    
    public async Task<IList<ApplicationUser>> GetAllForAdmin()
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var list = await context.Users
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .ToListAsync();

        return list;
    }

    public async Task<IList<ApplicationUser>> GetAllForAdminPaged(int skip, int take)
    {
        // Ensure sensible bounds for skip/take
        if (skip < 0) skip = 0;
        if (take <= 0) take = 50; 
        await using var context = await dbContextFactory.CreateDbContextAsync();

        var list = await context.Users
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Skip(skip)
            .Take(take)
            .ToListAsync();

        return list;
    }

    public async Task<IList<ApplicationUser>> GetAll()
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        
        var list = await GetConsumerUsersQuery(context)
            .OrderByDescending(e => e.LastOrdered)
            .ToListAsync();

        return list;
    }
    
    public async Task<IList<ApplicationUser>> GetAllPaged(int skip, int take)
    {
        // Ensure sensible bounds for skip/take
        if (skip < 0) skip = 0;
        if (take <= 0) take = 50; // default page size when invalid
        await using var context = await dbContextFactory.CreateDbContextAsync();

        var list = await GetConsumerUsersQuery(context)
            .OrderByDescending(e => e.LastOrdered)
            .Skip(skip)
            .Take(take)
            .ToListAsync();

        return list;
    }
    
    public async Task<IList<ApplicationUser>> GetByIds(IEnumerable<string> ids)
    {
        var idList = ids.ToList();
        if (idList.Count == 0) return new List<ApplicationUser>();

        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.Users
            .AsNoTracking()
            .Where(u => idList.Contains(u.Id))
            .ToListAsync();
    }

    public async Task<IList<string>> GetTopActiveUserIds(int take)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();

        return await GetConsumerUsersQuery(context)
            .Where(s => s.Orders.Any())
            .OrderByDescending(e => e.LastOrdered)
            .Select(u => u.Id)
            .Take(take)
            .ToListAsync();
    }

    public async Task<IList<string>> GetConsumerIds()
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await GetConsumerUsersQuery(context).Select(u => u.Id).ToListAsync();
    }

    public async Task<IList<string>> GetIdsWithSaldoBelowNotNotifiedSince(decimal threshold, DateTime notifiedBefore)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await GetConsumerUsersQuery(context)
            .Where(u => u.Saldo < threshold && (u.LowBalanceNotifiedOn == null || u.LowBalanceNotifiedOn < notifiedBefore))
            .Select(u => u.Id)
            .ToListAsync();
    }

    public async Task SetLowBalanceNotifiedOn(IEnumerable<string> userIds, DateTime notifiedOn)
    {
        var ids = userIds.ToList();
        if (ids.Count == 0) return;

        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.Users
            .Where(u => ids.Contains(u.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.LowBalanceNotifiedOn, notifiedOn));
    }

    public async Task<IList<ApplicationUser>> Search(string term, int take)
    {
        var lower = term.ToLowerInvariant();
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await GetConsumerUsersQuery(context)
            .AsNoTracking()
            .Where(u => u.Name.ToLower().Contains(lower)
                        || u.Surname.ToLower().Contains(lower)
                        || (u.UserName != null && u.UserName.ToLower().Contains(lower)))
            .OrderBy(u => u.Name)
            .ThenBy(u => u.Surname)
            .ThenBy(u => u.Id)
            .Take(take)
            .ToListAsync();
    }

    public async Task Archive(string userId, string anonymousUserName, DateTime archivedOn)
    {
        // SQL Server and PostgreSQL retry on transient errors, and a retrying strategy refuses a transaction it
        // doesn't run itself: the whole unit goes through the strategy so a retry starts it again.
        await using var strategyContext = await dbContextFactory.CreateDbContextAsync();
        var strategy = strategyContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var context = await dbContextFactory.CreateDbContextAsync();
            await using var transaction = await context.Database.BeginTransactionAsync();

            var updated = await context.Users
                .Where(u => u.Id == userId)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.Name, OldMemberName)
                    .SetProperty(u => u.Surname, string.Empty)
                    .SetProperty(u => u.Description, (string?)null)
                    .SetProperty(u => u.Email, (string?)null)
                    .SetProperty(u => u.NormalizedEmail, (string?)null)
                    .SetProperty(u => u.EmailConfirmed, false)
                    .SetProperty(u => u.PhoneNumber, (string?)null)
                    .SetProperty(u => u.PhoneNumberConfirmed, false)
                    .SetProperty(u => u.UserName, anonymousUserName)
                    .SetProperty(u => u.NormalizedUserName, anonymousUserName.ToUpperInvariant())
                    .SetProperty(u => u.PasswordHash, (string?)null)
                    .SetProperty(u => u.SecurityStamp, Guid.NewGuid().ToString("N").ToUpperInvariant())
                    .SetProperty(u => u.ConcurrencyStamp, Guid.NewGuid().ToString())
                    .SetProperty(u => u.TwoFactorEnabled, false)
                    .SetProperty(u => u.LockoutEnabled, true)
                    .SetProperty(u => u.LockoutEnd, DateTimeOffset.MaxValue)
                    .SetProperty(u => u.AccessFailedCount, 0)
                    .SetProperty(u => u.CalendarFeedToken, (string?)null)
                    .SetProperty(u => u.BirthdayMonth, (int?)null)
                    .SetProperty(u => u.BirthdayDay, (int?)null)
                    .SetProperty(u => u.ProfileImageId, (Guid?)null)
                    .SetProperty(u => u.ArchivedOn, archivedOn));
            if (updated == 0) throw new NotFoundException("ApplicationUser not found");

            // Sign-in data: roles, claims, external logins, tokens (authenticator key, recovery codes) and passkeys.
            await context.UserRoles.Where(r => r.UserId == userId).ExecuteDeleteAsync();
            await context.UserClaims.Where(c => c.UserId == userId).ExecuteDeleteAsync();
            await context.UserLogins.Where(l => l.UserId == userId).ExecuteDeleteAsync();
            await context.UserTokens.Where(t => t.UserId == userId).ExecuteDeleteAsync();
            // Passkeys are in the model with Identity schema version 3 (the app); a context built without the
            // Identity options (repository tests) doesn't have the table.
            if (context.Model.FindEntityType(typeof(IdentityUserPasskey<string>)) != null)
            {
                await context.UserPasskeys.Where(p => p.UserId == userId).ExecuteDeleteAsync();
            }

            await context.PushSubscription.Where(p => p.UserId == userId).ExecuteDeleteAsync();
            await context.DevicePushToken.Where(t => t.UserId == userId).ExecuteDeleteAsync();
            await context.Notification.Where(n => n.UserId == userId).ExecuteDeleteAsync();

            await transaction.CommitAsync();
        });
    }

    public async Task<IList<ApplicationUser>> GetWithBirthday(IReadOnlyCollection<(int Month, int Day)> days)
    {
        if (days.Count == 0) return [];
        var months = days.Select(d => (int?)d.Month).Distinct().ToList();
        var dayNumbers = days.Select(d => (int?)d.Day).Distinct().ToList();

        await using var context = await dbContextFactory.CreateDbContextAsync();
        var candidates = await GetConsumerUsersQuery(context)
            .Where(u => months.Contains(u.BirthdayMonth) && dayNumbers.Contains(u.BirthdayDay))
            .ToListAsync();
        return candidates
            .Where(u => days.Contains((u.BirthdayMonth!.Value, u.BirthdayDay!.Value)))
            .OrderBy(u => u.Name).ThenBy(u => u.Surname)
            .ToList();
    }

    public async Task<IList<ApplicationUser>> GetAllWithBirthday()
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await GetConsumerUsersQuery(context)
            .Where(u => u.BirthdayMonth != null && u.BirthdayDay != null)
            .OrderBy(u => u.BirthdayMonth).ThenBy(u => u.BirthdayDay)
            .ToListAsync();
    }

    public async Task SetBirthday(string userId, int? month, int? day)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var updated = await context.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.BirthdayMonth, month)
                .SetProperty(u => u.BirthdayDay, day));
        if (updated == 0) throw new NotFoundException("ApplicationUser not found");
    }

    /// <summary>The display name of an archived account.</summary>
    public const string OldMemberName = "Oud-lid";

    private static IQueryable<ApplicationUser> GetConsumerUsersQuery(ApplicationDbContext context)
    {
        // Members who order: not kiosk, guest (waiting for approval) or review accounts, and not archived
        // (archived accounts have no roles left anyway).
        return context.Users
            .Where(u => u.ArchivedOn == null && context.UserRoles
                .Any(ur => ur.UserId == u.Id &&
                    context.Roles.Any(r => r.Id == ur.RoleId && r.Name != Roles.Kiosk && r.Name != Roles.Guest && r.Name != Roles.Reviewer)));
    }
}