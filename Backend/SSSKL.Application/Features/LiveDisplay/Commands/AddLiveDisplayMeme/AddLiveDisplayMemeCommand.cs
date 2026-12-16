using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.LiveDisplay.Commands.AddLiveDisplayMeme;

/// <summary>Adds a picture to the live display, re-encoded like event images.</summary>
public sealed record AddLiveDisplayMemeCommand(Stream ImageContent, string ContentType, string? FileName = null)
    : IRequest<LiveDisplayMemeDto>;
