using SSSKL.Domain.Constants;

namespace SSSKL.Contracts.Dto.Api.v1;

public class ApplicationUserDetailedDto
{
    public string Id { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public bool EmailConfirmed { get; set; }
    public string? PhoneNumber { get; set; }
    public bool PhoneNumberConfirmed { get; set; }

    // Personal name fields
    public string? Name { get; set; }
    public string? Surname { get; set; }
    public string FullName { get; set; } = string.Empty;

    // Application-specific fields
    public decimal Saldo { get; set; }
    public DateTime LastOrdered { get; set; }

    // Profile picture URL (nullable)
    public string? ProfilePictureUrl { get; set; }

    // User Profile description
    public string? Description { get; set; }

    // Roles assigned to the user
    public IList<string> Roles { get; set; } = new List<string>();

    /// <summary>
    /// Only on <c>GET v1/applicationuser/me</c>: true for an admin who must set up 2FA or a passkey before admin
    /// endpoints work again. Null elsewhere.
    /// </summary>
    public bool? SecondFactorRequired { get; set; }

    /// <summary>
    /// Only on <c>GET v1/applicationuser/me</c>: true while the user hasn't seen the "Ontdek SSSKL" page since it
    /// was last reset. The SPA and the app open it once by themselves (members only). Null elsewhere.
    /// </summary>
    public bool? FeatureTourPending { get; set; }
}
