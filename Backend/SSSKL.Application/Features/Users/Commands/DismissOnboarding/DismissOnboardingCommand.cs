using Mediator;

namespace SSSKL.Application.Features.Users.Commands.DismissOnboarding;

/// <summary>Closes the signed-in user's onboarding checklist, on every device.</summary>
public sealed record DismissOnboardingCommand(string UserId) : IRequest;
