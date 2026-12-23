using SSSKL.Domain.Entities;

namespace SSSKL.Contracts.Repositories;

public interface IInviteLinkRepository
{
    /// <summary>The newest links first.</summary>
    Task<IList<InviteLink>> GetRecent(int take);
    Task<InviteLink?> GetByCode(string code);
    Task Add(InviteLink link);
    /// <summary>Switches the link off; false when it doesn't exist.</summary>
    Task<bool> Revoke(Guid id, DateTime revokedOn);
    /// <summary>
    /// Counts one use when the link still works (not revoked, not expired, below its maximum), in one conditional
    /// update so two registrations can't both take the last use. False when it no longer works.
    /// </summary>
    Task<bool> TryUse(string code, DateTime nowUtc);
}
