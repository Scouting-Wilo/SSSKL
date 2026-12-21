using SSSKL.Application.Test.Util;
using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using SSSKL.Application.Features.YearInReview;
using SSSKL.Application.Features.YearInReview.Queries.GetYearInReview;
using SSSKL.Application.Features.YearInReview.Queries.GetYearInReviewStatus;
using SSSKL.Application.Shared;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Test.Features.YearInReview;

[TestClass]
public class YearInReviewHandlerTests
{
    private IYearInReviewRepository _repository = null!;
    private IApplicationUserRepository _users = null!;
    private IGlobalSettingRepository _settings = null!;
    private IUserRoleProvider _roles = null!;
    private FakeTimeProvider _time = null!;
    private TestFeatureSwitches _features = null!;

    [TestInitialize]
    public void Init()
    {
        _repository = Substitute.For<IYearInReviewRepository>();
        _users = Substitute.For<IApplicationUserRepository>();
        _settings = Substitute.For<IGlobalSettingRepository>();
        _roles = Substitute.For<IUserRoleProvider>();
        _features = new TestFeatureSwitches();
        _time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero));
        _roles.GetRoles(Arg.Any<string>()).Returns([Roles.User]);
        _roles.GetRoles("admin").Returns([Roles.Admin]);
        _users.GetById(Arg.Any<string>()).Returns(ci => new ApplicationUser { Id = ci.Arg<string>(), UserName = "ricardo", Name = "Ricardo" });
        _repository.GetOrders(default!, default, default).ReturnsForAnyArgs(new List<YearOrder>());
        _repository.GetItemTotalsPerUser(default, default).ReturnsForAnyArgs(new List<int>());
        LiveOn("2026-12-20");
    }

    private void LiveOn(string? day) =>
        _settings.GetByKey(GlobalSettingsKeys.YearInReviewLiveOn)
            .Returns(day is null ? null : new GlobalSetting { Key = GlobalSettingsKeys.YearInReviewLiveOn, Value = day });

    private GetYearInReviewHandler Handler() => new(_repository, _users, _settings, _roles, _time, _features);
    private GetYearInReviewStatusHandler StatusHandler() => new(_settings, _roles, _time, _features);

    // UTC times; December is UTC+1 in Amsterdam.
    private static YearOrder Order(int month, int day, int hourUtc, string product, int amount, decimal paid, Guid? productId = null) =>
        new(new DateTime(2026, month, day, hourUtc, 0, 0, DateTimeKind.Utc), productId, product, null, amount, paid);

    [TestMethod]
    [DataRow("2026-12-20", 2026)]
    [DataRow("2027-01-05", 2026)]
    [DataRow("2026-07-01", 2026)]
    [DataRow("2027-06-30", 2026)]
    public void ReviewYear_DecemberAndJanuaryCoverTheYearJustEnded(string day, int year) =>
        YearInReviewSchedule.ReviewYear(DateOnly.Parse(day)).Should().Be(year);

    [TestMethod]
    public void IsOpen_ForSixtyDaysFromTheLiveDay()
    {
        var live = new DateOnly(2026, 12, 20);
        YearInReviewSchedule.IsOpen(live, live.AddDays(-1)).Should().BeFalse();
        YearInReviewSchedule.IsOpen(live, live).Should().BeTrue();
        YearInReviewSchedule.IsOpen(live, live.AddDays(59)).Should().BeTrue();
        YearInReviewSchedule.IsOpen(live, live.AddDays(60)).Should().BeFalse();
    }

    [TestMethod]
    public void Evening_OrdersAfterMidnightCountForTheEveningBefore()
    {
        // 00:30 on the 13th in Amsterdam (23:30 UTC on the 12th) and 05:59 on the 13th: still the 12th's evening.
        YearInReviewSchedule.Evening(new DateTime(2026, 12, 12, 23, 30, 0, DateTimeKind.Utc)).Should().Be(new DateOnly(2026, 12, 12));
        YearInReviewSchedule.Evening(new DateTime(2026, 12, 13, 4, 59, 0, DateTimeKind.Utc)).Should().Be(new DateOnly(2026, 12, 12));
        YearInReviewSchedule.Evening(new DateTime(2026, 12, 13, 5, 0, 0, DateTimeKind.Utc)).Should().Be(new DateOnly(2026, 12, 13));
    }

    [TestMethod]
    public void LongestStreak_FindsTheLongestRun()
    {
        List<DateOnly> days =
        [
            new(2026, 1, 1), new(2026, 1, 2), new(2026, 1, 5), new(2026, 1, 6), new(2026, 1, 7), new(2026, 2, 1),
        ];

        var (length, from, to) = GetYearInReviewHandler.LongestStreak(days);

        length.Should().Be(3);
        from.Should().Be(new DateOnly(2026, 1, 5));
        to.Should().Be(new DateOnly(2026, 1, 7));
    }

    [TestMethod]
    public async Task Status_OpenForMembersFromTheLiveDay()
    {
        var status = await StatusHandler().Handle(new GetYearInReviewStatusQuery("me"), CancellationToken.None);

        status.Available.Should().BeTrue();
        status.Year.Should().Be(2026);
        status.LiveOn.Should().Be("2026-12-20");
        status.AvailableUntil.Should().Be("2027-02-17");
        status.IsPreview.Should().BeFalse();
    }

    [TestMethod]
    public async Task Status_BeforeTheLiveDay_OnlyAdminsPreview()
    {
        LiveOn("2026-12-28");

        var member = await StatusHandler().Handle(new GetYearInReviewStatusQuery("me"), CancellationToken.None);
        var admin = await StatusHandler().Handle(new GetYearInReviewStatusQuery("admin"), CancellationToken.None);

        member.Available.Should().BeFalse();
        member.Year.Should().BeNull();
        admin.Available.Should().BeTrue();
        admin.IsPreview.Should().BeTrue();
        admin.Year.Should().Be(2026);
    }

    [TestMethod]
    public async Task SwitchedOff_NobodyOpensTheReview_ButThisYearStaysOpenForTheStats()
    {
        _time.SetUtcNow(new DateTimeOffset(2027, 1, 10, 12, 0, 0, TimeSpan.Zero));
        LiveOn("2027-01-05");
        _features.Disabled.Add(AppFeatures.YearInReview);

        var member = await StatusHandler().Handle(new GetYearInReviewStatusQuery("me"), CancellationToken.None);
        var admin = await StatusHandler().Handle(new GetYearInReviewStatusQuery("admin"), CancellationToken.None);
        var review = () => Handler().Handle(new GetYearInReviewQuery("admin", 2026), CancellationToken.None).AsTask();
        var thisYear = await Handler().Handle(new GetYearInReviewQuery("me", 2027), CancellationToken.None);

        member.Available.Should().BeFalse();
        admin.Available.Should().BeFalse();
        admin.IsPreview.Should().BeFalse();
        await review.Should().ThrowAsync<NotFoundException>();
        thisYear.Year.Should().Be(2027);
    }

    [TestMethod]
    public async Task Status_NotScheduled_AdminsPreviewThisYear()
    {
        LiveOn(null);

        var admin = await StatusHandler().Handle(new GetYearInReviewStatusQuery("admin"), CancellationToken.None);

        admin.Should().Match<SSSKL.Contracts.Dto.Api.v1.YearInReviewStatusDto>(s => s.Available && s.IsPreview && s.Year == 2026 && s.LiveOn == null);
    }

    [TestMethod]
    public async Task Review_NotOpen_Is404ForMembers_ButTheCurrentYearStaysAllowed()
    {
        LiveOn("2026-12-28");

        var review = () => Handler().Handle(new GetYearInReviewQuery("me"), CancellationToken.None).AsTask();
        var lastYear = () => Handler().Handle(new GetYearInReviewQuery("me", 2025), CancellationToken.None).AsTask();
        await review.Should().ThrowAsync<NotFoundException>();
        await lastYear.Should().ThrowAsync<NotFoundException>();

        var thisYear = await Handler().Handle(new GetYearInReviewQuery("me", 2026), CancellationToken.None);
        thisYear.Year.Should().Be(2026);
    }

    [TestMethod]
    public async Task Review_AddsUpTheYear()
    {
        var bier = Guid.NewGuid();
        _repository.GetOrders(default!, default, default).ReturnsForAnyArgs(new List<YearOrder>
        {
            Order(3, 6, 20, "Bier", 3, 3.60m, bier),
            Order(3, 6, 23, "Bier", 2, 2.40m, bier),   // 00:00 on the 7th: still the 6th's evening
            Order(3, 7, 19, "Cola", 1, 1.00m),
            Order(3, 8, 19, "Bier", 1, 1.20m, bier),
            Order(5, 1, 18, "Chips", 1, 0.80m),
            Order(5, 1, 18, "Wijn", 1, 2.00m),
        });
        _repository.GetItemTotalsPerUser(default, default).ReturnsForAnyArgs(new List<int> { 9, 20, 9, 3, 1 });
        _repository.CountEventsAttended(default!, default, default, default).ReturnsForAnyArgs(4);
        _repository.GetTopUpTotal(default!, default, default).ReturnsForAnyArgs(50m);
        _repository.GetBestQuote(default!, default, default).ReturnsForAnyArgs(new YearQuote(Guid.NewGuid(), "Nog eentje dan", 12));

        var dto = await Handler().Handle(new GetYearInReviewQuery("me"), CancellationToken.None);

        dto.Year.Should().Be(2026);
        dto.DisplayName.Should().Be("Ricardo");
        dto.TotalOrders.Should().Be(6);
        dto.TotalItems.Should().Be(9);
        dto.TotalSpent.Should().Be(11.00m);
        dto.TotalTopUp.Should().Be(50m);
        dto.ActiveDays.Should().Be(4);
        dto.TopProducts.Select(p => (p.Name, p.Items)).Should().Equal(("Bier", 6), ("Wijn", 1), ("Cola", 1));
        dto.BusiestEvening!.Date.Should().Be("2026-03-06");
        dto.BusiestEvening.Items.Should().Be(5);
        dto.LongestStreak.Should().Be(3);
        dto.LongestStreakFrom.Should().Be("2026-03-06");
        dto.LongestStreakTo.Should().Be("2026-03-08");
        dto.EventsAttended.Should().Be(4);
        dto.BestQuote!.Text.Should().Be("Nog eentje dan");
        dto.Rank.Should().Be(2);
        dto.RankOf.Should().Be(5);
    }

    [TestMethod]
    public async Task Review_WithoutOrders_HasNoRankOrEvening()
    {
        var dto = await Handler().Handle(new GetYearInReviewQuery("me"), CancellationToken.None);

        dto.TotalItems.Should().Be(0);
        dto.Rank.Should().BeNull();
        dto.BusiestEvening.Should().BeNull();
        dto.LongestStreak.Should().Be(0);
        dto.TopProducts.Should().BeEmpty();
        await _repository.DidNotReceiveWithAnyArgs().GetItemTotalsPerUser(default, default);
    }

    [TestMethod]
    public async Task Review_AsksForTheDutchYear()
    {
        await Handler().Handle(new GetYearInReviewQuery("me"), CancellationToken.None);

        await _repository.Received(1).GetOrders("me",
            new DateTime(2025, 12, 31, 23, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 31, 23, 0, 0, DateTimeKind.Utc));
    }
}
