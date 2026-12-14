using Mediator;

namespace SSSKL.Application.Features.Users.Commands.SignOutEverywhere;

/// <summary>
/// Signs the user out on every device: a new security stamp makes every refresh token (and, within the validation
/// interval, every cookie) invalid, and all push registrations are removed. Access tokens already handed out keep
/// working until they expire (an hour at most). Emails the user a security alert.
/// </summary>
public sealed record SignOutEverywhereCommand(string UserId) : IRequest;
