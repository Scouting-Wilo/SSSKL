namespace SSSKL.Contracts.Services;

/// <summary>The signed-in user of the current request; both null outside a request (background jobs).</summary>
public interface ICurrentActor
{
    string? UserId { get; }
    string? UserName { get; }

    /// <summary>
    /// True when the signed-in user is an admin who hasn't set up the second factor that admin powers require
    /// (<c>Security:RequireAdminSecondFactor</c>): role checks then treat them as a member, not an admin.
    /// </summary>
    bool AdminRestricted => false;
}
