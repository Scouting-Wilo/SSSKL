namespace SSSKL.Application.Util;

/// <summary>
/// Phone numbers are stored in international (E.164) form, e.g. <c>+31612345678</c>, so WhatsApp can reach them.
/// Members and admins type them however they like: Dutch numbers starting with 0 get +31.
/// </summary>
public static class PhoneNumbers
{
    public const string InvalidMessage =
        "Vul een geldig telefoonnummer in, bijvoorbeeld 06 12345678 of +31 6 12345678.";

    private const string DutchCountryCode = "31";

    /// <summary>
    /// <paramref name="value"/> as +&lt;country code&gt;&lt;number&gt;, or null when it is empty. Spaces, dashes,
    /// dots, slashes and brackets are ignored; 00 counts as +, a single leading 0 as a Dutch number.
    /// </summary>
    /// <exception cref="ArgumentException">Not a phone number.</exception>
    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;

        var compact = new string(value.Where(c => !char.IsWhiteSpace(c) && c is not ('-' or '.' or '/' or '(' or ')')).ToArray());
        // "+31 (0)6 ..." is a common way to write a Dutch number; the brackets are gone by now
        if (compact.StartsWith("+310")) compact = "+31" + compact[4..];

        string digits;
        if (compact.StartsWith('+')) digits = compact[1..];
        else if (compact.StartsWith("00")) digits = compact[2..];
        else if (compact.StartsWith('0')) digits = DutchCountryCode + compact[1..];
        else throw new ArgumentException(InvalidMessage);

        // E.164: at most 15 digits, a country code never starts with 0. Dutch numbers have 9 digits after +31.
        if (digits.Length is < 8 or > 15 || digits[0] == '0' || !digits.All(char.IsAsciiDigit))
            throw new ArgumentException(InvalidMessage);
        if (digits.StartsWith(DutchCountryCode) && digits.Length != DutchCountryCode.Length + 9)
            throw new ArgumentException(InvalidMessage);

        return "+" + digits;
    }

    /// <summary>The digits WhatsApp expects in the <c>to</c> field: the E.164 number without +.</summary>
    public static string ToWhatsAppId(string e164) => e164.TrimStart('+');
}
