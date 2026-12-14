using Mediator;

namespace SSSKL.Application.Features.Users.Commands.NotifyPendingRegistration;

/// <summary>
/// Sent when a self-registered user confirms their email: tells the admins (in-app and push) that the account
/// waits for approval. Does nothing when the account isn't pending (e.g. an existing member confirming an email change).
/// </summary>
public sealed record NotifyPendingRegistrationCommand(string UserId) : IRequest;
