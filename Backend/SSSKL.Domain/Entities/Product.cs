using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SSSKL.Domain.Entities
{
    public class Product : BaseModel
    {
        [Required]
        [DisplayName("Naam")]
        public string Name { get; set; } = string.Empty;
        
        [DisplayName("Beschrijving")]
        public string Description { get; set; } = string.Empty;
        
        [Required]
        [DisplayName("Prijs")]
        [Column(TypeName = "decimal(18,2)")]
        [RegularExpression(@"^\d+.\d{0,2}$",ErrorMessage = "Prijs moet 2 cijfers achter de komma hebben")]
        public decimal Price { get; set; }
        
        [Required]
        [DisplayName("Voorraad")]
        public int Stock { get; set; }
        
        [DisplayName("Bestellingen")] 
        public IList<Order> Orders { get; set; } = new List<Order>();

        [DisplayName("Leaderboard Ingeschakeld")]
        public bool EnableLeaderboard { get; set; } = true;
        /// <summary>
        /// Whether orders count down <see cref="Stock"/>. Untracked products are always available and never low on stock.
        /// </summary>
        [DisplayName("Voorraad bijhouden")]
        public bool TrackStock { get; set; } = true;

        /// <summary>The POS group; null: "no category".</summary>
        public Guid? CategoryId { get; set; }
        public ProductCategory? Category { get; set; }

        /// <summary>The picture on the POS tile; null: the tile shows the name only.</summary>
        public Guid? ImageId { get; set; }
        public ProductImage? Image { get; set; }

        /// <summary>The low-stock threshold when the <c>LowStockThreshold</c> global setting isn't set.</summary>
        public const int DefaultLowStockThreshold = 5;

        /// <summary>Whether the stock is tracked and at or below <paramref name="threshold"/>.</summary>
        public bool IsLowStock(int threshold) => TrackStock && Stock <= threshold;
    }
}
