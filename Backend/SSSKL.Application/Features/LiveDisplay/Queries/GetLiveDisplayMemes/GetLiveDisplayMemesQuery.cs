using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.LiveDisplay.Queries.GetLiveDisplayMemes;

/// <summary>Every live display meme, newest first.</summary>
public sealed record GetLiveDisplayMemesQuery : IRequest<IReadOnlyList<LiveDisplayMemeDto>>;
