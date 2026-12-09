namespace SSSKL.Domain.Entities;

/// <summary>
/// The <c>Idempotency-Key</c> of a placed order request, so that a retry of the same request (for example after
/// the connection dropped before the answer arrived) returns the first answer instead of charging again.
/// </summary>
public class OrderRequestKey
{
    /// <summary>The caller's user id and the client's key, so one account can't see another's results.</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>A hash of the order request, to refuse the same key for a different order.</summary>
    public string RequestHash { get; set; } = string.Empty;

    /// <summary>The <c>OrderPlacedDto</c> that was returned, as JSON.</summary>
    public string Result { get; set; } = string.Empty;

    public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
}
