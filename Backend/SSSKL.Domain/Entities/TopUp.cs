using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SSSKL.Domain.Entities;

public class TopUp : BaseModel
{
    [Required]
    [DisplayName("Gebruiker")]
    public ApplicationUser User { get; set; } = null!;
    [Required]
    [DisplayName("Saldo")]
    [RegularExpression(@"^\d+.\d{0,2}$",ErrorMessage = "Saldo moet 2 cijfers achter de komma hebben")]
    [Column(TypeName = "decimal(18,2)")]
    public decimal Saldo { get; set; }

    public const int MaxDescriptionLength = 100;

    /// <summary>
    /// Why the saldo changed, shown in the member's saldo history. Null for plain top-ups; set for charges
    /// (negative <see cref="Saldo"/>, e.g. "Contributie 2027"), which an admin books for many members at once.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>A charge takes money off the saldo; it isn't a top-up for the stats and achievements.</summary>
    public bool IsCharge => Saldo < 0;
}