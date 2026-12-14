
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Views;

public partial class AboutPage : ContentPage
{
    private static readonly Uri AuthorUrl = new("https://ricardotill.nl");
    // AGPL: the source of the app (and of the API it talks to). A fork that ships a modified app points these at its
    // own repository.
    private static readonly Uri GitHubUrl = new("https://github.com/Scouting-Wilo/SSSKL");
    private static readonly Uri LicensesUrl = new("https://github.com/Scouting-Wilo/SSSKL/blob/master/THIRD-PARTY-NOTICES.md");

    public AboutPage()
    {
        InitializeComponent();
        VersionLabel.Text = $"v{AppInfo.Current.VersionString}";
        GitHubButton.Command = new Command(async () => await Launcher.Default.TryOpenAsync(GitHubUrl));
    }

    private async void OnAuthorTapped(object? sender, TappedEventArgs e) => await Launcher.Default.TryOpenAsync(AuthorUrl);

    private async void OnLicensesTapped(object? sender, TappedEventArgs e) => await Launcher.Default.TryOpenAsync(LicensesUrl);

    private async void OnMailTapped(object? sender, TappedEventArgs e) =>
        await Launcher.Default.TryOpenAsync(new Uri($"mailto:{Texts.ContactEmail}"));
}
