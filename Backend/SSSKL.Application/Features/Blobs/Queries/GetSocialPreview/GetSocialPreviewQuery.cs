using Mediator;

namespace SSSKL.Application.Features.Blobs.Queries.GetSocialPreview;

/// <summary>An event image cropped and scaled to 1200x630 as a JPEG under 300 KB, for Open Graph previews.</summary>
public sealed record GetSocialPreviewQuery(Guid Id) : IRequest<SocialPreview>;

/// <summary>The JPEG preview image.</summary>
/// <param name="CreatedOn">When the source image was stored, for Last-Modified.</param>
public sealed record SocialPreview(Stream Content, DateTime CreatedOn);
