namespace SSSKL.Contracts.Dto.Api.v1;

public class ApplicationUserDto
{
    public string Id { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public decimal Saldo { get; set; }
    public DateTime LastOrdered { get; set; }
    public string? ProfilePictureUrl { get; set; }
    public string? Description { get; set; }

    /// <summary>Only in the admin user list (<c>GET v1/applicationuser/admin</c>): waiting for approval. Null elsewhere.</summary>
    public bool? MembershipPending { get; set; }

    /// <summary>Only in the admin user list: when the account was archived (null when active or elsewhere).</summary>
    public DateTime? ArchivedOn { get; set; }

    /// <summary>Only in the admin user list: the account's role names (null elsewhere).</summary>
    public IList<string>? Roles { get; set; }
}

