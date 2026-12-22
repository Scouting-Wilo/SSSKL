using Mediator;
using SSSKL.Application.Util;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Blobs.Queries.GetSocialPreview;

internal sealed class GetSocialPreviewHandler(IBlobStorageItemRepository blobStorageItemRepository, IBlobStorageAgent blobAgent)
    : IRequestHandler<GetSocialPreviewQuery, SocialPreview>
{
    /// <summary>The size WhatsApp, Facebook and the like show large previews at (1.91:1).</summary>
    internal const int Width = 1200;
    internal const int Height = 630;

    /// <summary>WhatsApp skips preview images much over 300 KB.</summary>
    internal const int MaxBytes = 300 * 1024;

    private static readonly int[] Qualities = [80, 70, 60, 50];

    public async ValueTask<SocialPreview> Handle(GetSocialPreviewQuery request, CancellationToken cancellationToken)
    {
        var image = await blobStorageItemRepository.GetById(request.Id)
                    ?? throw new NotFoundException("Image not found");

        using var stream = await blobAgent.OpenDownloadStreamAsync(image.FileName);
        using var sourceImage = await SafeImageLoader.LoadAsync(stream, seen => seen.Width >= Width && seen.Height >= Height, cancellationToken);

        // Centre crop to 1.91:1 and scale (up or down) to exactly 1200x630, so og:image:width/height are always right.
        // The JPEG carries no metadata (camera, location).
        using var preview = WebImage.CoverCrop(sourceImage, Width, Height);

        // The caller owns the stream on success (the controller's file result disposes it); dispose it here otherwise.
        var outputStream = new MemoryStream();
        try
        {
            // The best quality that stays under WhatsApp's limit (a busy photo can need a lower one)
            foreach (var quality in Qualities)
            {
                outputStream.SetLength(0);
                await using var jpeg = WebImage.EncodeJpeg(preview, quality);
                await jpeg.CopyToAsync(outputStream, cancellationToken);
                if (outputStream.Length <= MaxBytes) break;
            }
            outputStream.Position = 0;
            return new SocialPreview(outputStream, image.CreatedOn);
        }
        catch
        {
            await outputStream.DisposeAsync();
            throw;
        }
    }
}
