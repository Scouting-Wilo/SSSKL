using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute.ExceptionExtensions;
using NSubstitute;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Configuration;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Test.Presentation.ViewModels;

[TestClass]
public class ProfileViewModelTests
{
    private readonly ISssklApi _api = Substitute.For<ISssklApi>();
    private readonly IUserDialogs _dialogs = Substitute.For<IUserDialogs>();
    private readonly IPhotoPicker _photoPicker = Substitute.For<IPhotoPicker>();
    private readonly IAppNavigator _navigator = Substitute.For<IAppNavigator>();

    private ProfileViewModel CreateSut() => new(
        _api,
        new CurrentUserService(_api),
        _dialogs,
        _photoPicker,
        _navigator,
        new AppEndpoints(new Uri("https://api.test"), new Uri("https://web.test")),
        ProfileOnboardingTests.CreatePush(_api, Substitute.For<SSSKL.Mobile.Core.Push.IPushPlatform>(), new SSSKL.Mobile.Test.Util.InMemorySettingsStore()),
        new SSSKL.Mobile.Presentation.Services.NotificationInbox(_api, NullLogger<SSSKL.Mobile.Presentation.Services.NotificationInbox>.Instance),
        NullLogger<ProfileViewModel>.Instance);

    [TestMethod]
    public async Task LoadAsync_RefreshesTheUnreadNotifications()
    {
        // Arrange
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = "me", FullName = "Jan Jansen" });
        _api.GetStatsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new UserStats());
        _api.GetAchievementEntriesAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns([]);
        _api.GetUnreadNotificationCountAsync(Arg.Any<CancellationToken>()).Returns(3);
        var sut = CreateSut();

        // Act
        await sut.LoadCommand.ExecuteAsync(null);

        // Assert
        sut.Inbox.BadgeText.Should().Be("3");
        sut.Inbox.Summary.Should().Be("3 nieuwe notificaties");
    }

    [TestMethod]
    public async Task OpenNotificationsCommand_OpensTheNotifications()
    {
        // Act
        await CreateSut().OpenNotificationsCommand.ExecuteAsync(null);

        // Assert
        await _navigator.Received(1).OpenAsync("notifications");
    }

    [TestMethod]
    public async Task ChangePictureCommand_PickerThrows_ShowsAlertInsteadOfCrashing()
    {
        // Arrange
        _photoPicker.PickAsync().ThrowsAsync(new NotSupportedException("no camera roll permission"));
        var sut = CreateSut();

        // Act
        var act = () => sut.ChangePictureCommand.ExecuteAsync(null);

        // Assert
        await act.Should().NotThrowAsync();
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.ProfilePictureFailed);
        await _api.DidNotReceiveWithAnyArgs().UploadProfilePictureAsync(default!, default);
    }

    [TestMethod]
    public async Task ChangePictureCommand_PickerCancelled_DoesNothing()
    {
        // Arrange
        _photoPicker.PickAsync().ThrowsAsync(new OperationCanceledException());
        var sut = CreateSut();

        // Act
        await sut.ChangePictureCommand.ExecuteAsync(null);

        // Assert
        await _dialogs.DidNotReceiveWithAnyArgs().AlertAsync(default!, default!);
        await _api.DidNotReceiveWithAnyArgs().UploadProfilePictureAsync(default!, default);
    }

    [TestMethod]
    public async Task ChangePictureCommand_PickedPhoto_Uploads()
    {
        // Arrange
        _photoPicker.PickAsync().Returns(new PickedPhoto("foto.jpg", "image/jpeg", [1, 2, 3]));
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = "1", FullName = "Ik Zelf", Roles = [RoleNames.User] });
        var sut = CreateSut();

        // Act
        await sut.ChangePictureCommand.ExecuteAsync(null);

        // Assert
        await _api.Received(1).UploadProfilePictureAsync(Arg.Is<Base64FileUpload>(f => f.FileName == "foto.jpg" && f.Base64Content == "AQID"), Arg.Any<CancellationToken>());
        await _dialogs.Received(1).ToastAsync(Texts.ProfilePictureUpdated);
    }

    [TestMethod]
    public async Task PictureActions_WithoutPicture_PicksAPhotoStraightAway()
    {
        // Arrange
        _photoPicker.PickAsync().Returns(default(PickedPhoto?));
        var sut = CreateSut();

        // Act
        await sut.PictureActionsCommand.ExecuteAsync(null);

        // Assert
        await _photoPicker.Received(1).PickAsync();
        await _dialogs.DidNotReceiveWithAnyArgs().ActionSheetAsync(default, default!, default);
    }

    [TestMethod]
    public async Task PictureActions_Remove_DeletesWithoutASecondConfirmation()
    {
        // Arrange
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = "1", FullName = "Ik Zelf", Roles = [RoleNames.User] });
        _dialogs.ActionSheetAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string[]>())
            .Returns(Texts.RemoveProfilePicture);
        var sut = CreateSut();
        sut.PictureUrl = "https://api.test/picture";

        // Act
        await sut.PictureActionsCommand.ExecuteAsync(null);

        // Assert
        await _api.Received(1).DeleteProfilePictureAsync(Arg.Any<CancellationToken>());
        await _dialogs.DidNotReceiveWithAnyArgs().ConfirmAsync(default!, default!, default!, default!);
    }

    [TestMethod]
    public async Task PictureActions_Cancelled_DoesNothing()
    {
        // Arrange
        _dialogs.ActionSheetAsync(Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<string[]>())
            .Returns(default(string?));
        var sut = CreateSut();
        sut.PictureUrl = "https://api.test/picture";

        // Act
        await sut.PictureActionsCommand.ExecuteAsync(null);

        // Assert
        await _api.DidNotReceiveWithAnyArgs().DeleteProfilePictureAsync(default);
        await _photoPicker.DidNotReceiveWithAnyArgs().PickAsync();
    }

    [TestMethod]
    public void EditDescriptionCommand_FillsTheDraftAsPlainText()
    {
        // Arrange
        var sut = CreateSut();
        sut.DescriptionHtml = "<p>Hoi</p><p><br></p><p>Ik ben Jan</p>";

        // Act
        sut.EditDescriptionCommand.Execute(null);

        // Assert
        sut.IsEditingDescription.Should().BeTrue();
        sut.DescriptionDraft.Should().Be("Hoi\n\nIk ben Jan");
        sut.HasNoDescription.Should().BeFalse();
    }

    [TestMethod]
    public async Task SaveDescriptionCommand_SendsOnlyTheDescriptionAsHtml()
    {
        // Arrange
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser { Id = "1", FullName = "Jan" });
        var sut = CreateSut();
        sut.EditDescriptionCommand.Execute(null);
        sut.DescriptionDraft = "Hoi & doei";

        // Act
        await sut.SaveDescriptionCommand.ExecuteAsync(null);

        // Assert
        await _api.Received(1).UpdateMeAsync(new SelfUpdate(null, null, null, "<p>Hoi &amp; doei</p>"), Arg.Any<CancellationToken>());
        sut.DescriptionHtml.Should().Be("<p>Hoi &amp; doei</p>");
        sut.IsEditingDescription.Should().BeFalse();
        await _dialogs.Received(1).ToastAsync(Texts.DescriptionSaved);
    }

    [TestMethod]
    public async Task SaveDescriptionCommand_Cleared_SendsEmptyToRemoveIt()
    {
        // Arrange
        var sut = CreateSut();
        sut.DescriptionHtml = "<p>Oud</p>";
        sut.EditDescriptionCommand.Execute(null);
        sut.DescriptionDraft = "  ";

        // Act
        await sut.SaveDescriptionCommand.ExecuteAsync(null);

        // Assert
        await _api.Received(1).UpdateMeAsync(new SelfUpdate(null, null, null, ""), Arg.Any<CancellationToken>());
        sut.DescriptionHtml.Should().BeNull();
        sut.HasNoDescription.Should().BeTrue();
    }

    [TestMethod]
    public async Task SaveDescriptionCommand_Unchanged_KeepsTheFormattedHtml()
    {
        // Arrange
        var sut = CreateSut();
        sut.DescriptionHtml = "<p><strong>Vet</strong></p>";
        sut.EditDescriptionCommand.Execute(null);

        // Act
        await sut.SaveDescriptionCommand.ExecuteAsync(null);

        // Assert
        await _api.DidNotReceiveWithAnyArgs().UpdateMeAsync(default!, default);
        await _dialogs.DidNotReceiveWithAnyArgs().ConfirmAsync(default!, default!, default!, default!);
        sut.IsEditingDescription.Should().BeFalse();
        sut.DescriptionHtml.Should().Be("<p><strong>Vet</strong></p>");
    }

    [TestMethod]
    public async Task SaveDescriptionCommand_FormattingWouldBeLost_DeclinedKeepsEditing()
    {
        // Arrange
        _dialogs.ConfirmAsync(default!, default!, default!, default!).ReturnsForAnyArgs(false);
        var sut = CreateSut();
        sut.DescriptionHtml = "<p><strong>Vet</strong></p>";
        sut.EditDescriptionCommand.Execute(null);
        sut.DescriptionDraft = "Niet meer vet";

        // Act
        await sut.SaveDescriptionCommand.ExecuteAsync(null);

        // Assert
        await _dialogs.Received(1).ConfirmAsync(Texts.DescriptionLosesFormattingTitle, Texts.DescriptionLosesFormatting, Texts.SaveAnyway, Texts.Cancel);
        await _api.DidNotReceiveWithAnyArgs().UpdateMeAsync(default!, default);
        sut.IsEditingDescription.Should().BeTrue();
    }

    [TestMethod]
    public async Task SaveDescriptionCommand_Fails_ShowsAlertAndKeepsTheDraft()
    {
        // Arrange
        _api.UpdateMeAsync(Arg.Any<SelfUpdate>(), Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("offline"));
        var sut = CreateSut();
        sut.EditDescriptionCommand.Execute(null);
        sut.DescriptionDraft = "Nieuw";

        // Act
        await sut.SaveDescriptionCommand.ExecuteAsync(null);

        // Assert
        await _dialogs.Received(1).AlertAsync(Texts.Error, Texts.DescriptionSaveFailed);
        sut.IsEditingDescription.Should().BeTrue();
        sut.DescriptionDraft.Should().Be("Nieuw");
        sut.IsSavingDescription.Should().BeFalse();
    }

    [TestMethod]
    public async Task Load_AchievementsSwitchedOff_SkipsThem()
    {
        _api.GetMeAsync(Arg.Any<CancellationToken>()).Returns(new CurrentUser
        {
            Id = "1", FullName = "Ik Zelf", Roles = [RoleNames.User], DisabledFeatures = [AppFeatures.Achievements],
        });
        _api.GetStatsAsync("1", Arg.Any<CancellationToken>()).Returns(new UserStats { UserId = "1", TotalOrders = 3 });
        _api.GetOnboardingAsync(Arg.Any<CancellationToken>()).Returns(new OnboardingState(true, true, true, true, true));
        var sut = CreateSut();

        await sut.LoadAsync();

        sut.ShowsAchievements.Should().BeFalse();
        sut.HasLoaded.Should().BeTrue();
        sut.TotalOrders.Should().Be(3);
        await _api.DidNotReceive().GetAchievementEntriesAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
