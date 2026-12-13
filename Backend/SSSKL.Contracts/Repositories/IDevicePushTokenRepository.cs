using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

public interface IDevicePushTokenRepository
{
    /// <summary>Stores the token for the user; a token another user registered before moves to this user.</summary>
    Task Upsert(string userId, string token, DevicePlatform platform);

    /// <summary>Removes the user's token; does nothing when the user doesn't have it.</summary>
    Task Delete(string userId, string token);

    Task<IList<DevicePushToken>> GetForUser(string userId);

    /// <summary>Removes one of the user's tokens; false when the user has none with that id.</summary>
    Task<bool> DeleteById(string userId, Guid id);

    Task DeleteAllForUser(string userId);

    /// <summary>Removes tokens the push service rejected (uninstalled app, expired token).</summary>
    Task DeleteTokens(IEnumerable<string> tokens);

    /// <summary>Deletes tokens the app hasn't registered again since <paramref name="cutoff"/> (UTC); returns how many.</summary>
    Task<int> DeleteNotUpdatedSince(DateTime cutoff);
}
