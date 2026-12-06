using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SSSKL.Contracts.Dto.Api.v1
{
    public class ProductDto
    {
        public Guid Id { get; set; }
        public required string Name { get; set; }
        public string? Description { get; set; }
        public decimal Price { get; set; }
        public int Stock { get; set; }
        public bool EnableLeaderboard { get; set; }
        /// <summary>Whether orders count down the stock. False: the product is always available.</summary>
        public bool TrackStock { get; set; } = true;
        /// <summary>The stock is tracked and at or below the low-stock threshold.</summary>
        public bool IsLowStock { get; set; }

    }

    public class ProductCreateDto
    {
        [Required]
        public required string Name { get; set; }
        public string? Description { get; set; }
        [Required, JsonRequired]
        public decimal Price { get; set; }
        [Required, JsonRequired]
        public int Stock { get; set; }
        [JsonRequired]
        public bool EnableLeaderboard { get; set; }
        /// <summary>Left out (null): tracked when creating, unchanged when updating.</summary>
        public bool? TrackStock { get; set; }

    }

    public class ProductUpdateDto
    {
        [Required, JsonRequired]
        public Guid Id { get; set; }
        [Required]
        public required string Name { get; set; }
        public string? Description { get; set; }
        [Required, JsonRequired]
        public decimal Price { get; set; }
        [Required, JsonRequired]
        public int Stock { get; set; }
        [JsonRequired]
        public bool EnableLeaderboard { get; set; }
        /// <summary>Left out (null): tracked when creating, unchanged when updating.</summary>
        public bool? TrackStock { get; set; }

    }
}

