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
        /// <summary>The POS group; null: no category.</summary>
        public Guid? CategoryId { get; set; }
        public string? CategoryName { get; set; }
        /// <summary>The picture (a square JPEG) under /api/v1/blob/product/image/{id}; null: none.</summary>
        public string? ImageUrl { get; set; }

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
        /// <summary>The POS group; null or empty: no category. The picture is uploaded separately (POST v1/product/{id}/image).</summary>
        public Guid? CategoryId { get; set; }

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
        /// <summary>
        /// The POS group. Null (left out): unchanged, so clients that don't know categories keep it;
        /// <see cref="Guid.Empty"/>: no category. The picture is uploaded separately (POST v1/product/{id}/image).
        /// </summary>
        public Guid? CategoryId { get; set; }

    }
}

