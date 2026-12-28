using Mediator;

namespace SSSKL.Application.Features.Users.Commands.DeleteUser;

/// <summary>
/// "Deletes" an account by archiving it (see <see cref="SSSKL.Contracts.Repositories.IApplicationUserRepository.Archive"/>).
/// An account still waiting for approval without any history
/// (<see cref="SSSKL.Contracts.Repositories.IApplicationUserRepository.HasHistory"/>) is deleted for good instead.
/// </summary>
/// <param name="SelfService">
/// True when members delete their own account: refused (409) while their saldo isn't zero. Admins may archive
/// an account with any saldo; the saldo then stays visible in the admin user list.
/// </param>
public sealed record DeleteUserCommand(UserReference User, bool SelfService = false) : IRequest;
