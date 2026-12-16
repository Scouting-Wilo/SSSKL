using Mediator;

namespace SSSKL.Application.Features.LiveDisplay.Commands.DeleteLiveDisplayMeme;

/// <summary>Removes a picture from the live display and deletes its blob.</summary>
public sealed record DeleteLiveDisplayMemeCommand(Guid Id) : IRequest;
