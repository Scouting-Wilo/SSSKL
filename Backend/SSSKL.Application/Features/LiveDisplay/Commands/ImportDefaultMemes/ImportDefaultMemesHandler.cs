using System.Globalization;
using Mediator;
using Microsoft.Extensions.Logging;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Features.LiveDisplay.Commands.ImportDefaultMemes;

internal sealed partial class ImportDefaultMemesHandler(
    ILiveDisplayMemeRepository repository,
    IBlobStorageAgent blobStorageAgent,
    IGlobalSettingRepository globalSettingRepository,
    ILogger<ImportDefaultMemesHandler> logger) : IRequestHandler<ImportDefaultMemesCommand, int>
{
    public async ValueTask<int> Handle(ImportDefaultMemesCommand request, CancellationToken cancellationToken)
    {
        var done = await globalSettingRepository.GetByKey(GlobalSettingsKeys.LiveDisplayDefaultMemesImportedOn);
        if (!string.IsNullOrWhiteSpace(done?.Value)) return 0;

        var imported = 0;
        // Admins who already manage their own memes don't get the old ones back.
        if (await repository.Count() == 0)
        {
            foreach (var meme in request.Memes)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    await using var content = meme.Open();
                    await MemeStore.AddAsync(repository, blobStorageAgent, content, "image/jpeg", cancellationToken);
                    imported++;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // One broken file must not stop the others; admins can add it again by hand.
                    LogMemeFailed(logger, ex, meme.FileName);
                }
            }
        }

        // Marked done either way: never import twice, and never bring back memes an admin deleted.
        await globalSettingRepository.Upsert(GlobalSettingsKeys.LiveDisplayDefaultMemesImportedOn,
            request.NowUtc.ToString("O", CultureInfo.InvariantCulture));
        LogDone(logger, imported);
        return imported;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Importing the default live display meme {FileName} failed")]
    private static partial void LogMemeFailed(ILogger logger, Exception exception, string fileName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Imported {Count} default live display memes")]
    private static partial void LogDone(ILogger logger, int count);
}
