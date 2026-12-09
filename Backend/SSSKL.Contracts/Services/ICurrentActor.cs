namespace SSSKL.Contracts.Services;

/// <summary>The signed-in user of the current request; both null outside a request (background jobs).</summary>
public interface ICurrentActor
{
    string? UserId { get; }
    string? UserName { get; }
}
