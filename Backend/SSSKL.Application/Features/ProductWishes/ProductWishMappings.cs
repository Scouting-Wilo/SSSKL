using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.ProductWishes;

internal static class ProductWishMappings
{
    public static ProductWishDto ToDto(this ProductWishWithVotes item, string userId, bool isAdmin) => new()
    {
        Id = item.Wish.Id,
        Name = item.Wish.Name,
        Note = item.Wish.Note,
        CreatedOn = item.Wish.CreatedOn,
        CreatedById = item.Wish.CreatedById,
        CreatedByName = item.Wish.CreatedBy?.FullName,
        Status = ToText(item.Wish.Status),
        StatusChangedOn = item.Wish.StatusChangedOn,
        VoteCount = item.VoteCount,
        HasVoted = item.HasVoted,
        CanDelete = isAdmin || (item.Wish.CreatedById == userId && item.Wish.Status == ProductWishStatus.Open),
    };

    public static string ToText(ProductWishStatus status) => status switch
    {
        ProductWishStatus.Added => ProductWishStatuses.Added,
        ProductWishStatus.Declined => ProductWishStatuses.Declined,
        _ => ProductWishStatuses.Open,
    };

    /// <summary>Parses a status; <c>all</c> (only when <paramref name="allowAll"/>) gives null. Throws ArgumentException otherwise.</summary>
    public static ProductWishStatus? Parse(string? status, bool allowAll)
    {
        switch (status?.Trim().ToLowerInvariant())
        {
            case null or "" or ProductWishStatuses.Open:
                return ProductWishStatus.Open;
            case ProductWishStatuses.Added:
                return ProductWishStatus.Added;
            case ProductWishStatuses.Declined:
                return ProductWishStatus.Declined;
            case ProductWishStatuses.All when allowAll:
                return null;
            default:
                throw new ArgumentException("Onbekende status.");
        }
    }
}
