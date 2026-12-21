using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.TopUps.Queries.GetTopUpInstructions;

/// <summary>"Zo waardeer je op": the top-up instructions admins set in the global settings.</summary>
public sealed record GetTopUpInstructionsQuery : IRequest<TopUpInstructionsDto>;
