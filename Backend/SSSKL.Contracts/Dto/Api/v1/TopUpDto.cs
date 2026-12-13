using System;

namespace SSSKL.Contracts.Dto.Api.v1;

public class TopUpDto
{
    public Guid Id { get; set; }
    public string? UserName { get; set; }
    public decimal Saldo { get; set; }
    public DateTime CreatedOn { get; set; }
    /// <summary>Why the saldo changed (e.g. "Contributie 2027" for a charge, which has a negative saldo); null for plain top-ups.</summary>
    public string? Description { get; set; }
}

