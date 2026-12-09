using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SSSKL.Contracts.Repositories;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Shared;

internal sealed class AuditLog(
    IAuditRepository auditRepository,
    ICurrentActor currentActor,
    TimeProvider timeProvider,
    ILogger<AuditLog> logger) : IAuditLog
{
    /// <summary>The longest JSON stored for <c>Before</c> or <c>After</c>; longer values are cut.</summary>
    internal const int MaxValueLength = 4000;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public async Task RecordAsync(AuditRecord record, CancellationToken cancellationToken = default)
    {
        try
        {
            await auditRepository.Create(new AuditEntry
            {
                CreatedOn = timeProvider.GetUtcNow().UtcDateTime,
                ActorId = currentActor.UserId,
                ActorName = currentActor.UserName,
                Action = record.Action,
                TargetType = record.TargetType,
                TargetId = record.TargetId,
                TargetName = Cut(record.TargetName, 256),
                TargetUserId = record.TargetUserId,
                TargetUserName = Cut(record.TargetUserName, 256),
                Amount = record.Amount,
                Before = Serialize(record.Before),
                After = Serialize(record.After)
            });
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Writing the audit entry {AuditAction} failed", record.Action);
        }
    }

    internal static string? Serialize(object? value)
    {
        if (value is null) return null;
        return Cut(JsonSerializer.Serialize(value, value.GetType(), JsonOptions), MaxValueLength);
    }

    private static string? Cut(string? value, int max) =>
        value is { Length: > 0 } && value.Length > max ? value[..max] : value;
}

/// <summary>Builds the before/after pair of an update, keeping only the values that changed.</summary>
public static class AuditDiff
{
    /// <summary>Null when nothing changed.</summary>
    public static (Dictionary<string, object?> Before, Dictionary<string, object?> After)? Changes(
        IReadOnlyDictionary<string, object?> before, IReadOnlyDictionary<string, object?> after)
    {
        var changedBefore = new Dictionary<string, object?>();
        var changedAfter = new Dictionary<string, object?>();
        foreach (var (key, newValue) in after)
        {
            before.TryGetValue(key, out var oldValue);
            if (Equals(oldValue, newValue)) continue;
            changedBefore[key] = oldValue;
            changedAfter[key] = newValue;
        }
        return changedAfter.Count == 0 ? null : (changedBefore, changedAfter);
    }
}
