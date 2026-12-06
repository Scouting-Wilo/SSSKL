using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class NotificationPreferenceRepository(IDbContextFactory<ApplicationDbContext> dbContextFactory) : INotificationPreferenceRepository
{
    public async Task<IList<NotificationPreference>> GetForUser(string userId)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.NotificationPreference
            .AsNoTracking()
            .Where(p => p.UserId == userId)
            .ToListAsync();
    }

    public async Task Set(string userId, IReadOnlyDictionary<NotificationType, bool> pushEnabled)
    {
        if (pushEnabled.Count == 0) return;

        await using var context = await dbContextFactory.CreateDbContextAsync();
        var types = pushEnabled.Keys.ToList();
        var existing = await context.NotificationPreference
            .Where(p => p.UserId == userId && types.Contains(p.Type))
            .ToDictionaryAsync(p => p.Type);

        foreach (var (type, enabled) in pushEnabled)
        {
            if (existing.TryGetValue(type, out var preference))
            {
                preference.PushEnabled = enabled;
            }
            else
            {
                context.NotificationPreference.Add(new NotificationPreference
                {
                    UserId = userId,
                    Type = type,
                    PushEnabled = enabled
                });
            }
        }

        await context.SaveChangesAsync();
    }

    public async Task<ISet<string>> GetUserIdsWithPushDisabled(NotificationType type, IEnumerable<string> userIds)
    {
        var ids = userIds.ToList();
        if (ids.Count == 0) return new HashSet<string>(StringComparer.Ordinal);

        await using var context = await dbContextFactory.CreateDbContextAsync();
        var query = context.NotificationPreference.Where(p => p.Type == type && !p.PushEnabled);
        // Large lists (a quote for everyone) would make a huge IN (...); the few opt-outs are filtered in memory then.
        if (ids.Count <= 500)
        {
            query = query.Where(p => ids.Contains(p.UserId));
        }

        var disabled = await query.Select(p => p.UserId).ToListAsync();
        var requested = ids.ToHashSet(StringComparer.Ordinal);
        return disabled.Where(requested.Contains).ToHashSet(StringComparer.Ordinal);
    }
}
