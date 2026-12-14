using Microsoft.AspNetCore.Identity;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Processing;
using SSSKL.Application.Util;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Users;

internal static class ProfilePictures
{
    public const int Size = 400;
    public const string ContentType = "image/png";

    /// <summary>
    /// The 400x400 PNG stored as a profile picture, positioned at the start. Profile pictures are public (leaderboards,
    /// the live display), so all metadata is dropped: a phone photo's EXIF can hold where it was taken.
    /// </summary>
    public static async Task<MemoryStream> EncodeAsync(Stream input, CancellationToken cancellationToken)
    {
        using var image = await SafeImageLoader.LoadAsync(input, cancellationToken);
        image.Mutate(x => x.Resize(new ResizeOptions
        {
            Size = new Size(Size, Size),
            Mode = ResizeMode.Crop
        }));
        WebImage.StripMetadata(image);

        var output = new MemoryStream();
        await image.SaveAsPngAsync(output, new PngEncoder { SkipMetadata = true }, cancellationToken);
        output.Position = 0;
        return output;
    }

    /// <summary>
    /// Stores <paramref name="png"/> (from <see cref="EncodeAsync"/>) as the user's profile picture and deletes the old
    /// one. The new picture gets a new id, so its URL is new too and no cache serves the old file in its place.
    /// </summary>
    public static async Task Replace(ApplicationUser user, Stream png, IUserImageRepository userImageRepository,
        IBlobStorageAgent blobAgent, UserManager<ApplicationUser> userManager)
    {
        var fileName = $"profile-{user.Id}-{Guid.NewGuid()}.png";
        var blobItem = await blobAgent.UploadFileToBlobAsync(fileName, ContentType, png);

        await Remove(user, userImageRepository, blobAgent, userManager);

        var userImage = UserImage.ToUserImage(blobItem);
        userImage.User = user;
        user.ProfileImageId = userImage.Id;

        await userImageRepository.Add(userImage);
        await userManager.UpdateAsync(user);
    }

    /// <summary>Deletes the user's current profile picture blob and record, if there is one.</summary>
    public static async Task Remove(ApplicationUser user, IUserImageRepository userImageRepository, IBlobStorageAgent blobAgent, UserManager<ApplicationUser> userManager)
    {
        if (user.ProfileImageId == null) return;

        var profileImage = await userImageRepository.GetById(user.ProfileImageId.Value);
        if (profileImage == null) return;

        await blobAgent.DeleteFileToBlobAsync(profileImage.FileName);
        user.ProfileImageId = null;
        await userImageRepository.Delete(profileImage);
        await userManager.UpdateAsync(user);
    }
}
