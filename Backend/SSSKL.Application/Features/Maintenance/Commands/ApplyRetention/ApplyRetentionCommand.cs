using Mediator;

namespace SSSKL.Application.Features.Maintenance.Commands.ApplyRetention;

/// <summary>
/// The nightly data retention cleanup (DataRetentionService in the API): deletes notifications, audit entries,
/// stale app push tokens, unconfirmed accounts without history and event photos (with their files) once they are older than their retention
/// period (<see cref="RetentionSettings"/>). Orders, top-ups and order corrections are never touched.
/// </summary>
/// <param name="Now">The current time, UTC.</param>
public sealed record ApplyRetentionCommand(DateTime Now) : IRequest<RetentionResult>;

/// <summary>How many records of each kind were deleted.</summary>
public sealed record RetentionResult(int Notifications, int AuditEntries, int PushTokens, int UnconfirmedAccounts, int EventPhotos = 0)
{
    public int Total => Notifications + AuditEntries + PushTokens + UnconfirmedAccounts + EventPhotos;
}
