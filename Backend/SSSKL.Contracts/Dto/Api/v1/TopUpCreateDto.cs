using System.ComponentModel.DataAnnotations;

namespace SSSKL.Contracts.Dto.Api.v1;

public class TopUpCreateDto
{
    [Required]
    public string UserName { get; set; } = string.Empty;

    [Range(0.01, double.MaxValue, ErrorMessage = "Saldo must be greater than zero")]
    public decimal Saldo { get; set; }

    /// <summary>Optional note shown in the member's saldo history (e.g. "Contant"); at most 100 characters.</summary>
    [MaxLength(100)]
    public string? Description { get; set; }
}

