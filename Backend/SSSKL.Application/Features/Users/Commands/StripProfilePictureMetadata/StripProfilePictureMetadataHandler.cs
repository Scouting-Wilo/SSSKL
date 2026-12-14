using System.Globalization;
using Mediator;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Users.Commands.StripProfilePictureMetadata;

internal sealed partial class StripProfilePictureMetadataHandler(
    IApplicationUserRepository applicationUserRepository,
    UserManager<ApplicationUser> userManager,
    IUserImageRepository userImageRepository,
    IBlobStorageAgent blobAgent,
    IGlobalSettingRepository globalSettingRepository,
    ILogger<StripProfilePictureMetadataHandler> logger) : IRequestHandler<StripProfilePictureMetadataCommand, int>
{
    public async ValueTask<int> Handle(StripProfilePictureMetadataCommand request, CancellationToken cancellationToken)
    {
        var done = await globalSettingRepository.GetByKey(GlobalSettingsKeys.ProfilePictureMetadataStrippedOn);
        if (!string.IsNullOrWhiteSpace(done?.Value)) return 0;

        var reencoded = 0;
        var failed = 0;
        foreach (var userId in await applicationUserRepository.GetIdsWithProfilePicture())
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (await ReencodeAsync(userId, cancellationToken)) reencoded++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One broken picture must not stop the others; it stays as it is and the next run tries again.
                failed++;
                LogPictureFailed(logger, ex, userId);
            }
        }

        // Only marked done when every picture made it, so a failure is retried on the next run.
        if (failed == 0)
        {
            await globalSettingRepository.Upsert(GlobalSettingsKeys.ProfilePictureMetadataStrippedOn,
                request.NowUtc.ToString("O", CultureInfo.InvariantCulture));
        }

        LogDone(logger, reencoded, failed);
        return reencoded;
    }

    private async Task<bool> ReencodeAsync(string userId, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user?.ProfileImageId == null) return false;

        var image = await userImageRepository.GetById(user.ProfileImageId.Value);
        if (image == null) return false;

        await using var original = await blobAgent.OpenDownloadStreamAsync(image.FileName);
        await using var png = await ProfilePictures.EncodeAsync(original, cancellationToken);
        await ProfilePictures.Replace(user, png, userImageRepository, blobAgent, userManager);
        return true;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Re-encoding the profile picture of user {UserId} failed")]
    private static partial void LogPictureFailed(ILogger logger, Exception exception, string userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Profile picture metadata cleanup: {Reencoded} re-encoded, {Failed} failed")]
    private static partial void LogDone(ILogger logger, int reencoded, int failed);
}
