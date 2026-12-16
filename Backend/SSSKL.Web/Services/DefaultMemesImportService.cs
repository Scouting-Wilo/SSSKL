using Mediator;
using SSSKL.Application.Features.LiveDisplay.Commands.ImportDefaultMemes;

namespace SSSKL.Web.Services;

/// <summary>
/// Sends the one-off <see cref="ImportDefaultMemesCommand"/> shortly after start, with the memes that used to be built
/// into the website (embedded in this assembly). The command does nothing once it has run, so this only costs a
/// settings lookup on later starts. Off in the test environments.
/// </summary>
public sealed partial class DefaultMemesImportService(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<DefaultMemesImportService> logger) : BackgroundService
{
    internal const string ResourcePrefix = "SSSKL.Web.Memes.";
    internal static readonly TimeSpan StartDelay = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            // Let startup (migrations, seeding) finish first.
            await Task.Delay(StartDelay, timeProvider, stoppingToken);
            await RunOnceAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }

    internal async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            await sender.Send(new ImportDefaultMemesCommand(BuiltInMemes(), timeProvider.GetUtcNow().UtcDateTime),
                cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // The next start tries again.
            LogImportFailed(logger, ex);
        }
    }

    /// <summary>The embedded memes, in file name order.</summary>
    internal static IReadOnlyList<DefaultMeme> BuiltInMemes()
    {
        var assembly = typeof(DefaultMemesImportService).Assembly;
        return assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(n => new DefaultMeme(n[ResourcePrefix.Length..],
                () => assembly.GetManifestResourceStream(n)
                      ?? throw new InvalidOperationException($"Embedded meme {n} is missing.")))
            .ToList();
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Importing the default live display memes failed")]
    private static partial void LogImportFailed(ILogger logger, Exception exception);
}
