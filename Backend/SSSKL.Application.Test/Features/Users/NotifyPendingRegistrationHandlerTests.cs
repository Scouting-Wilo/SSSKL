using AwesomeAssertions;
using NSubstitute;
using SSSKL.Application.Features.Users.Commands.NotifyPendingRegistration;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Test.Features.Users;

[TestClass]
public class NotifyPendingRegistrationHandlerTests
{
    private readonly IApplicationUserRepository _users = Substitute.For<IApplicationUserRepository>();
    private readonly IUserRoleProvider _roles = Substitute.For<IUserRoleProvider>();
    private readonly IRoleRepository _roleRepository = Substitute.For<IRoleRepository>();
    private readonly IUserNotifier _notifier = Substitute.For<IUserNotifier>();

    private async Task Handle(string userId) =>
        await new NotifyPendingRegistrationHandler(_users, _roles, _roleRepository, _notifier)
            .Handle(new NotifyPendingRegistrationCommand(userId), CancellationToken.None);

    [TestInitialize]
    public void Setup()
    {
        _users.GetById("new").Returns(new ApplicationUser { Id = "new", UserName = "piet@example.com", Name = "Piet", Surname = "Jansen" });
        _roleRepository.GetUserIdsInRoles(Arg.Is<IEnumerable<string>>(r => r.Single() == Roles.Admin))
            .Returns(new List<string> { "admin-1", "admin-2" });
    }

    [TestMethod]
    public async Task PendingAccount_NotifiesTheAdminsWithPush()
    {
        _roles.GetRoles("new").Returns(new List<string> { Roles.Guest });

        await Handle("new");

        await _notifier.Received(1).NotifyManyAsync(
            Arg.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { "admin-1", "admin-2" })),
            "Nieuwe registratie",
            "Nieuwe registratie: Piet Jansen wacht op goedkeuring.",
            "/admin/users",
            true,
            NotificationType.AdminAlerts);
    }

    [TestMethod]
    public async Task ApprovedAccount_NotifiesNobody()
    {
        _roles.GetRoles("new").Returns(new List<string> { Roles.Guest, Roles.User });

        await Handle("new");

        await _notifier.DidNotReceiveWithAnyArgs().NotifyManyAsync(default, default!, default!);
    }

    [TestMethod]
    public async Task WithoutAName_UsesTheUserName()
    {
        _users.GetById("new").Returns(new ApplicationUser { Id = "new", UserName = "piet@example.com" });
        _roles.GetRoles("new").Returns(new List<string> { Roles.Guest });

        await Handle("new");

        await _notifier.Received(1).NotifyManyAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<string>(),
            Arg.Is<string>(m => m.Contains("piet@example.com")), Arg.Any<string>(), true, Arg.Any<NotificationType>());
    }
}
