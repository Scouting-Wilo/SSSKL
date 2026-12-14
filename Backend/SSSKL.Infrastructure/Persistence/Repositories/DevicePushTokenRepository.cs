using Microsoft.EntityFrameworkCore;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Infrastructure.Persistence.Repositories;

public class DevicePushTokenRepository(IDbContextFactory<ApplicationDbContext> dbContextFactory) : IDevicePushTokenRepository
{
    public async Task Upsert(string userId, string token, DevicePlatform platform)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        var now = DateTime.UtcNow;
        var id = Guid.NewGuid();
        var platformValue = (int)platform;

        // One statement, so two registrations of the same token at once (app start and resume, or a device
        // that changes hands) can't both try to insert it. A failed insert is logged as an error by EF Core
        // even when it is caught, which is what reached Sentry. One device, one user: whoever signed in
        // last on it gets its pushes.
        if (context.Database.IsSqlServer())
        {
            await context.Database.ExecuteSqlAsync(SqlServerUpsert(id, userId, token, platformValue, now));
            return;
        }

        if (context.Database.IsNpgsql())
        {
            await context.Database.ExecuteSqlAsync($"""
                INSERT INTO "DevicePushToken" ("Id", "CreatedOn", "Platform", "Token", "UpdatedOn", "UserId")
                VALUES ({id}, {now}, {platformValue}, {token}, {now}, {userId})
                ON CONFLICT ("Token") DO UPDATE SET
                    "UserId" = excluded."UserId", "Platform" = excluded."Platform", "UpdatedOn" = excluded."UpdatedOn";
                """);
            return;
        }

        if (context.Database.IsSqlite())
        {
            // EF Core stores Guids as upper-case text on SQLite; a Guid parameter would bind as a blob.
            var idText = id.ToString().ToUpperInvariant();
            await context.Database.ExecuteSqlAsync($"""
                INSERT INTO "DevicePushToken" ("Id", "CreatedOn", "Platform", "Token", "UpdatedOn", "UserId")
                VALUES ({idText}, {now}, {platformValue}, {token}, {now}, {userId})
                ON CONFLICT ("Token") DO UPDATE SET
                    "UserId" = excluded."UserId", "Platform" = excluded."Platform", "UpdatedOn" = excluded."UpdatedOn";
                """);
            return;
        }

        // Other providers (in-memory): no concurrent requests to guard against.
        var existing = await context.DevicePushToken.FirstOrDefaultAsync(t => t.Token == token);
        if (existing == null)
        {
            context.DevicePushToken.Add(new DevicePushToken
            {
                Id = id,
                UserId = userId,
                Token = token,
                Platform = platform,
                CreatedOn = now,
                UpdatedOn = now
            });
        }
        else
        {
            existing.UserId = userId;
            existing.Platform = platform;
            existing.UpdatedOn = now;
        }

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// The SQL Server upsert: HOLDLOCK keeps the key range locked between the match and the insert, so a
    /// concurrent MERGE for the same token waits and then updates instead of inserting.
    /// </summary>
    internal static FormattableString SqlServerUpsert(Guid id, string userId, string token, int platform, DateTime now) => $"""
        MERGE [DevicePushToken] WITH (HOLDLOCK) AS t
        USING (SELECT {token} AS Token) AS s ON t.[Token] = s.Token
        WHEN MATCHED THEN
            UPDATE SET [UserId] = {userId}, [Platform] = {platform}, [UpdatedOn] = {now}
        WHEN NOT MATCHED THEN
            INSERT ([Id], [CreatedOn], [Platform], [Token], [UpdatedOn], [UserId])
            VALUES ({id}, {now}, {platform}, {token}, {now}, {userId});
        """;

    public async Task Delete(string userId, string token)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.DevicePushToken
            .Where(t => t.UserId == userId && t.Token == token)
            .ExecuteDeleteAsync();
    }

    public async Task<IList<DevicePushToken>> GetForUser(string userId)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.DevicePushToken
            .AsNoTracking()
            .Where(t => t.UserId == userId)
            .ToListAsync();
    }

    public async Task<bool> DeleteById(string userId, Guid id)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.DevicePushToken.Where(t => t.UserId == userId && t.Id == id).ExecuteDeleteAsync() > 0;
    }

    public async Task DeleteAllForUser(string userId)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.DevicePushToken.Where(t => t.UserId == userId).ExecuteDeleteAsync();
    }

    public async Task<int> DeleteNotUpdatedSince(DateTime cutoff)
    {
        await using var context = await dbContextFactory.CreateDbContextAsync();
        return await context.DevicePushToken.Where(t => t.UpdatedOn < cutoff).ExecuteDeleteAsync();
    }

    public async Task DeleteTokens(IEnumerable<string> tokens)
    {
        var list = tokens.Distinct(StringComparer.Ordinal).ToList();
        if (list.Count == 0) return;

        await using var context = await dbContextFactory.CreateDbContextAsync();
        await context.DevicePushToken
            .Where(t => list.Contains(t.Token))
            .ExecuteDeleteAsync();
    }
}
