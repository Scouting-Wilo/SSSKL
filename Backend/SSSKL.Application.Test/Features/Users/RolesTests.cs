using AwesomeAssertions;
using SSSKL.Domain.Constants;

namespace SSSKL.Application.Test.Features.Users;

[TestClass]
public class RolesTests
{
    [TestMethod]
    [DataRow(new[] { "Guest" }, true)]
    [DataRow(new[] { "guest" }, true)]
    [DataRow(new[] { "Guest", "User" }, false)]
    [DataRow(new[] { "Guest", "Reviewer" }, false)]
    [DataRow(new[] { "Guest", "Kiosk" }, false)]
    [DataRow(new[] { "Guest", "Admin" }, false)]
    [DataRow(new[] { "Guest", "Leiding" }, true)]
    [DataRow(new[] { "User" }, false)]
    [DataRow(new string[0], false)]
    public void IsMembershipPending(string[] roles, bool expected) =>
        Roles.IsMembershipPending(roles).Should().Be(expected);

    [TestMethod]
    [DataRow(new[] { "Reviewer" }, true)]
    [DataRow(new[] { "Reviewer", "Guest" }, true)]
    [DataRow(new[] { "Reviewer", "User" }, false)]
    [DataRow(new[] { "Reviewer", "Kiosk" }, false)]
    [DataRow(new[] { "Reviewer", "Admin" }, false)]
    [DataRow(new[] { "User" }, false)]
    public void IsReadOnly(string[] roles, bool expected) =>
        Roles.IsReadOnly(roles).Should().Be(expected);

    [TestMethod]
    public void Reviewer_IsAProtectedSystemRole() =>
        Roles.AllProtected.Should().Contain(Roles.Reviewer);
}
