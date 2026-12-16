using Mediator;

namespace SSSKL.Application.Features.LiveDisplay.Commands.ImportDefaultMemes;

/// <summary>
/// One-off: adds the memes that used to be built into the website, so the live display keeps showing them after the
/// upgrade. Does nothing once <see cref="SSSKL.Domain.Constants.GlobalSettingsKeys.LiveDisplayDefaultMemesImportedOn"/>
/// is set, or when admins already added memes themselves. Returns how many were imported.
/// </summary>
public sealed record ImportDefaultMemesCommand(IReadOnlyList<DefaultMeme> Memes, DateTime NowUtc) : IRequest<int>;

/// <summary>A built-in meme: its file name and a way to open its JPEG.</summary>
public sealed record DefaultMeme(string FileName, Func<Stream> Open);
