namespace SSSKL.Domain.Exceptions;

/// <summary>
/// The request clashes with existing data, e.g. a duplicate name. The API returns 409, with the message as the
/// ProblemDetails <c>detail</c> and <see cref="Code"/>, when set, as its <c>code</c> so clients can act on it.
/// </summary>
public class ConflictException : Exception
{
    public ConflictException(string message) : base(message) { }

    public ConflictException(string message, string? code) : base(message) => Code = code;

    /// <summary><see cref="MinimumSaldo"/>: the order would take a saldo below the <c>MinimumSaldo</c> setting.</summary>
    public const string MinimumSaldo = "minimum_saldo";

    public string? Code { get; }
}
