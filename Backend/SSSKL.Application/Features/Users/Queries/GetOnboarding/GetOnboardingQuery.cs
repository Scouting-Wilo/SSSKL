using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Users.Queries.GetOnboarding;

/// <summary>The onboarding checklist of the signed-in user.</summary>
public sealed record GetOnboardingQuery(string UserId) : IRequest<OnboardingDto>;
