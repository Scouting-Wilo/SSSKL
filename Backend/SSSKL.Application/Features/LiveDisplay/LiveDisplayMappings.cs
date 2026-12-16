using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.LiveDisplay;

public static class LiveDisplayMappings
{
    public static string ImageUrl(Guid id) => $"/api/v1/blob/meme/image/{id}";

    public static LiveDisplayMemeDto ToDto(this LiveDisplayMeme meme) => new()
    {
        Id = meme.Id,
        ImageUrl = ImageUrl(meme.Id),
        CreatedOn = meme.CreatedOn
    };
}
