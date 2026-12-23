using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.GiftDraws;

internal static class GiftDrawMappings
{
    /// <summary>
    /// The draw as <paramref name="userId"/> sees it. Only their own lot is filled in: never put another
    /// participant's <see cref="GiftDrawParticipant.RecipientId"/> in the DTO.
    /// </summary>
    public static GiftDrawDto ToDto(this GiftDrawWithParticipants item, string userId, bool isAdmin)
    {
        var draw = item.Draw;
        var own = item.Participants.FirstOrDefault(p => p.UserId == userId);
        var recipient = own?.RecipientId == null ? null : item.Participants.FirstOrDefault(p => p.UserId == own.RecipientId);
        return new GiftDrawDto
        {
            Id = draw.Id,
            Name = draw.Name,
            Description = draw.Description,
            Budget = draw.Budget,
            ExchangeOn = draw.ExchangeOn,
            CreatedOn = draw.CreatedOn,
            CreatedById = draw.CreatedById,
            CreatedByName = draw.CreatedBy?.FullName,
            DrawnOn = draw.DrawnOn,
            IsDrawn = draw.DrawnOn != null,
            ParticipantCount = item.Participants.Count,
            IsParticipant = own != null,
            CanManage = isAdmin || draw.CreatedById == userId,
            MyWishlist = own?.Wishlist,
            Recipient = recipient == null ? null : ToMember(recipient, withWishlist: true),
            Participants = item.Participants
                .Select(p => ToMember(p, withWishlist: false))
                .OrderBy(p => p.FullName, StringComparer.CurrentCultureIgnoreCase)
                .ToList(),
        };
    }

    private static GiftDrawMemberDto ToMember(GiftDrawParticipant participant, bool withWishlist) => new()
    {
        Id = participant.UserId,
        FullName = participant.User?.FullName ?? "",
        ProfilePictureUrl = ProfilePictureUrl(participant.User),
        HasWishlist = !string.IsNullOrWhiteSpace(participant.Wishlist),
        Wishlist = withWishlist ? participant.Wishlist : null,
    };

    public static GiftDrawMemberDto ToMember(this ApplicationUser user) => new()
    {
        Id = user.Id,
        FullName = user.FullName,
        ProfilePictureUrl = ProfilePictureUrl(user),
    };

    private static string? ProfilePictureUrl(ApplicationUser? user) =>
        user?.ProfileImageId != null ? $"/api/v1/blob/profilepicture/image/{user.ProfileImageId}" : null;
}
