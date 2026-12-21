using System.Net;

namespace SSSKL.Mobile.Core.Api;

/// <summary>
/// A non-success API response; <see cref="Message"/> is the ProblemDetails detail or title when there is one, and
/// <see cref="Code"/> its <c>code</c> (e.g. <see cref="MinimumSaldo"/>).
/// </summary>
public sealed class ApiException(HttpStatusCode statusCode, string message, string? code = null) : Exception(message)
{
    /// <summary>An order was refused because it would take a saldo below the minimum.</summary>
    public const string MinimumSaldo = "minimum_saldo";

    public HttpStatusCode StatusCode { get; } = statusCode;
    public string? Code { get; } = code;
}
