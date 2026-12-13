namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>Charges <see cref="Amount"/> to each of <see cref="UserIds"/> (POST v1/topup/charge, and its preview).</summary>
public class MemberChargeDto
{
    public IList<string> UserIds { get; set; } = new List<string>();
    /// <summary>The amount taken off each member's saldo, positive (e.g. 25.00).</summary>
    public decimal Amount { get; set; }
    /// <summary>Shown in each member's saldo history and notification, e.g. "Contributie 2027".</summary>
    public string Description { get; set; } = string.Empty;
    /// <summary>
    /// Book it even for members whose saldo goes below the MinimumSaldo setting. Without it the API answers 409
    /// when any member would go below. Ignored by the preview.
    /// </summary>
    public bool AllowBelowMinimum { get; set; }
}

public class MemberChargePreviewDto
{
    /// <summary>The MinimumSaldo setting; null: no limit.</summary>
    public decimal? MinimumSaldo { get; set; }
    public IList<MemberChargePreviewItemDto> Members { get; set; } = new List<MemberChargePreviewItemDto>();
    /// <summary>The number of members in <see cref="Members"/> that go below <see cref="MinimumSaldo"/>.</summary>
    public int BelowMinimumCount { get; set; }
    public decimal Total { get; set; }
}

public class MemberChargePreviewItemDto
{
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public decimal Saldo { get; set; }
    public decimal NewSaldo { get; set; }
    public bool BelowMinimum { get; set; }
}

public class MemberChargeResultDto
{
    public int Count { get; set; }
    public decimal Total { get; set; }
    public int BelowMinimumCount { get; set; }
}
