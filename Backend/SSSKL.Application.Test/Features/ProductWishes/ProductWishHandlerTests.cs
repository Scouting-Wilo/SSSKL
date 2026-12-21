using AwesomeAssertions;
using NSubstitute;
using SSSKL.Application.Features.ProductWishes;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Test.Features.ProductWishes;

[TestClass]
public class ProductWishHandlerTests
{
    private const string UserId = "user-1";
    private IProductWishRepository _wishes = null!;
    private IUserRoleProvider _roles = null!;
    private IUserNotifier _notifier = null!;
    private IAuditLog _audit = null!;

    [TestInitialize]
    public void Setup()
    {
        _wishes = Substitute.For<IProductWishRepository>();
        _roles = Substitute.For<IUserRoleProvider>();
        _roles.GetRoles(Arg.Any<string>()).Returns([Roles.User]);
        _notifier = Substitute.For<IUserNotifier>();
        _audit = Substitute.For<IAuditLog>();
    }

    private static ProductWishWithVotes Wish(ProductWishStatus status = ProductWishStatus.Open, string createdBy = UserId) =>
        new(new ProductWish { Name = "Club-Mate", CreatedById = createdBy, Status = status }, 3, false);

    [TestMethod]
    [DataRow(null, ProductWishStatus.Open)]
    [DataRow("", ProductWishStatus.Open)]
    [DataRow("OPEN", ProductWishStatus.Open)]
    [DataRow("added", ProductWishStatus.Added)]
    [DataRow(" declined ", ProductWishStatus.Declined)]
    public void Parse_KnownStatuses(string? text, ProductWishStatus expected) =>
        ProductWishMappings.Parse(text, allowAll: false).Should().Be(expected);

    [TestMethod]
    public void Parse_All_OnlyWhenAllowed()
    {
        ProductWishMappings.Parse("all", allowAll: true).Should().BeNull();
        FluentActions.Invoking(() => ProductWishMappings.Parse("all", allowAll: false)).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => ProductWishMappings.Parse("later", allowAll: true)).Should().Throw<ArgumentException>();
    }

    [TestMethod]
    public void ToDto_CreatorMayDeleteOnlyWhileOpen()
    {
        Wish().ToDto(UserId, isAdmin: false).CanDelete.Should().BeTrue();
        Wish(ProductWishStatus.Added).ToDto(UserId, isAdmin: false).CanDelete.Should().BeFalse();
        Wish(createdBy: "other").ToDto(UserId, isAdmin: false).CanDelete.Should().BeFalse();
        Wish(createdBy: "other").ToDto(UserId, isAdmin: true).CanDelete.Should().BeTrue();
    }

    [TestMethod]
    public async Task Create_TooLongNote_Throws()
    {
        var handler = new CreateProductWishHandler(_wishes, _roles);
        var act = async () => await handler.Handle(
            new CreateProductWishCommand(UserId, "Cola", new string('x', ProductWish.MaxNoteLength + 1)), CancellationToken.None);
        await act.Should().ThrowAsync<ArgumentException>();
        await _wishes.DidNotReceive().Add(Arg.Any<ProductWish>());
    }

    [TestMethod]
    public async Task Create_TooManyOpenWishes_Conflicts()
    {
        _wishes.CountOpenCreatedBy(UserId).Returns(CreateProductWishHandler.MaxOpenPerUser);
        var handler = new CreateProductWishHandler(_wishes, _roles);
        var act = async () => await handler.Handle(new CreateProductWishCommand(UserId, "Cola", null), CancellationToken.None);
        await act.Should().ThrowAsync<ConflictException>();
    }

    [TestMethod]
    public async Task Create_TrimsAndStoresTheWish()
    {
        ProductWish? added = null;
        await _wishes.Add(Arg.Do<ProductWish>(w => added = w));
        _wishes.GetById(Arg.Any<Guid>(), UserId).Returns(_ => new ProductWishWithVotes(added!, 1, true));
        var handler = new CreateProductWishHandler(_wishes, _roles);

        var dto = await handler.Handle(new CreateProductWishCommand(UserId, "  Cola zero ", "   "), CancellationToken.None);

        added!.Name.Should().Be("Cola zero");
        added.Note.Should().BeNull();
        dto.VoteCount.Should().Be(1);
    }

    [TestMethod]
    public async Task SetStatus_NonAdmin_IsForbidden()
    {
        var handler = new SetProductWishStatusHandler(_wishes, _roles, _notifier, _audit, TimeProvider.System);
        var act = async () => await handler.Handle(new SetProductWishStatusCommand(Guid.NewGuid(), UserId, "added"), CancellationToken.None);
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [TestMethod]
    public async Task SetStatus_Declined_NotifiesOnlyTheCreatorWithoutPush()
    {
        _roles.GetRoles("admin").Returns([Roles.Admin]);
        var wish = Wish(createdBy: "creator");
        _wishes.GetById(wish.Wish.Id, "admin").Returns(wish);
        var handler = new SetProductWishStatusHandler(_wishes, _roles, _notifier, _audit, TimeProvider.System);

        await handler.Handle(new SetProductWishStatusCommand(wish.Wish.Id, "admin", "declined"), CancellationToken.None);

        await _wishes.Received(1).SetStatus(wish.Wish.Id, ProductWishStatus.Declined, Arg.Any<DateTime>());
        await _notifier.Received(1).NotifyAsync("creator", Arg.Any<string>(), Arg.Any<string>(), "/product-wishes", false,
            NotificationType.General);
        await _notifier.DidNotReceiveWithAnyArgs().NotifyManyAsync(default, default!, default!);
    }

    [TestMethod]
    public async Task SetStatus_Unchanged_DoesNothing()
    {
        _roles.GetRoles("admin").Returns([Roles.Admin]);
        var wish = Wish();
        _wishes.GetById(wish.Wish.Id, "admin").Returns(wish);
        var handler = new SetProductWishStatusHandler(_wishes, _roles, _notifier, _audit, TimeProvider.System);

        await handler.Handle(new SetProductWishStatusCommand(wish.Wish.Id, "admin", "open"), CancellationToken.None);

        await _wishes.DidNotReceiveWithAnyArgs().SetStatus(default, default, default);
        await _audit.DidNotReceiveWithAnyArgs().RecordAsync(default!);
    }

    [TestMethod]
    public async Task Toggle_OnAHandledWish_Conflicts()
    {
        var wish = Wish(ProductWishStatus.Added);
        _wishes.GetById(wish.Wish.Id, UserId).Returns(wish);
        var handler = new ToggleProductWishVoteHandler(_wishes, _roles);
        var act = async () => await handler.Handle(new ToggleProductWishVoteCommand(wish.Wish.Id, UserId), CancellationToken.None);
        await act.Should().ThrowAsync<ConflictException>();
    }

    [TestMethod]
    public async Task Get_UnknownWish_IsNotFound()
    {
        var handler = new ToggleProductWishVoteHandler(_wishes, _roles);
        var act = async () => await handler.Handle(new ToggleProductWishVoteCommand(Guid.NewGuid(), UserId), CancellationToken.None);
        await act.Should().ThrowAsync<NotFoundException>();
    }
}
