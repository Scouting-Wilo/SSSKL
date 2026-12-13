namespace SSSKL.Domain.Constants;

public static class Roles
{
    public const string Admin = "Admin";
    public const string User = "User";
    public const string Kiosk = "Kiosk";
    public const string Guest = "Guest";
    /// <summary>
    /// For app-store review accounts (Apple, Google): sees what members see but can't order or change shared data.
    /// </summary>
    public const string Reviewer = "Reviewer";

    public static readonly string[] AllProtected = { Admin, User, Kiosk, Guest, Reviewer };

    /// <summary>Roles that make an account a full member (or kiosk/admin), so it is no longer waiting for approval.</summary>
    private static readonly string[] Approved = { Admin, User, Kiosk, Reviewer };
    private static readonly string[] CanWrite = { Admin, User, Kiosk };

    /// <summary>
    /// A self-registered account that an admin hasn't approved yet: it has the Guest role and none of
    /// Admin, User, Kiosk or Reviewer.
    /// </summary>
    public static bool IsMembershipPending(IEnumerable<string> roles)
    {
        var list = roles as ICollection<string> ?? roles.ToList();
        return list.Contains(Guest, StringComparer.OrdinalIgnoreCase) &&
               !list.Any(r => Approved.Contains(r, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>A review account: Reviewer and none of Admin, User or Kiosk. It can read but not change shared data.</summary>
    public static bool IsReadOnly(IEnumerable<string> roles)
    {
        var list = roles as ICollection<string> ?? roles.ToList();
        return list.Contains(Reviewer, StringComparer.OrdinalIgnoreCase) &&
               !list.Any(r => CanWrite.Contains(r, StringComparer.OrdinalIgnoreCase));
    }
}
