using System.Collections.ObjectModel;
using System.Net;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Configuration;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>Who said the quote on the form: a member (<see cref="UserId"/>) or a typed name.</summary>
public sealed record QuoteAuthorChoice(string? UserId, string Name, string? PictureUrl)
{
    public string Initials => UserItemViewModel.InitialsOf(Name);
    public bool IsMember => UserId is not null;
    public string RemoveText => Texts.RemoveQuoteAuthor(Name);
}

/// <summary>
/// The quote form (SPA quotes?new and quotes?edit=&lt;id&gt;): the text, the day it was said, who said it (members
/// searched by name, or a typed name), the roles that may see it and, for a new quote, whether to notify everyone.
/// Like the SPA, the roles on offer are those the QuotesFeatureAllowedRoles setting lists (all when it is empty).
/// </summary>
public sealed partial class QuoteEditViewModel(
    ISssklApi api,
    CurrentUserService currentUser,
    IAppNavigator navigator,
    IUserDialogs dialogs,
    AppEndpoints endpoints,
    TimeProvider time,
    ILogger<QuoteEditViewModel> logger) : ObservableObject
{
    public const int MaxAuthorMatches = 6;

    private Guid? _id;
    private IReadOnlyList<QuoteAuthorChoice> _members = [];

    public ObservableCollection<QuoteAuthorChoice> Authors { get; } = [];
    public ObservableCollection<QuoteAuthorChoice> AuthorMatches { get; } = [];
    public ObservableCollection<RoleChoice> Roles { get; } = [];

    public bool IsNew => _id is null;
    public string PageTitle => IsNew ? Texts.NewQuote : Texts.EditQuote;

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial bool HasLoaded { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsSaving { get; set; }

    [ObservableProperty]
    public partial string Text { get; set; } = "";

    [ObservableProperty]
    public partial DateTime DateSaid { get; set; }

    /// <summary>A quote can't be said tomorrow.</summary>
    public DateTime MaximumDate => Display.ToLocal(time.GetUtcNow().UtcDateTime).Date;

    [ObservableProperty]
    public partial bool SendNotification { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAddTypedAuthor), nameof(AddTypedAuthorText))]
    public partial string AuthorQuery { get; set; } = "";

    public bool CanAddTypedAuthor => AuthorQuery.Trim().Length > 0;
    public string AddTypedAuthorText => Texts.AddQuoteAuthorName(AuthorQuery.Trim());
    public bool HasAuthors => Authors.Count > 0;
    public bool HasRoles => Roles.Count > 0;

    public void Initialize(Guid? id)
    {
        _id = id;
        OnPropertyChanged(nameof(IsNew));
        OnPropertyChanged(nameof(PageTitle));
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (HasLoaded || IsLoading)
        {
            return;
        }
        IsLoading = true;
        try
        {
            var me = currentUser.User ?? await currentUser.RefreshAsync(CancellationToken.None);
            var rolesTask = LoadQuietlyAsync(LoadRolesAsync, "roles");
            var membersTask = LoadQuietlyAsync(async () => (await api.GetUsersAsync(0, 1000, CancellationToken.None)).Items, "members");
            QuoteItem? quote = null;
            if (_id is { } id)
            {
                quote = await api.GetQuoteAsync(id, CancellationToken.None);
                if (!new QuoteRow(quote, endpoints).CanEditBy(me))
                {
                    await dialogs.AlertAsync(Texts.Error, Texts.EditQuoteNotAllowed);
                    await navigator.CloseAsync();
                    return;
                }
            }

            _members = (await membersTask ?? [])
                .Select(u => new QuoteAuthorChoice(u.Id, u.DisplayName, endpoints.ResolveApiUrl(u.ProfilePictureUrl)))
                .OrderBy(u => u.Name, StringComparer.Create(Display.Dutch, ignoreCase: true))
                .ToList();
            Authors.Clear();
            if (quote is null)
            {
                Text = "";
                DateSaid = MaximumDate;
            }
            else
            {
                Text = quote.Text;
                DateSaid = Display.ToLocal(quote.DateSaid).Date;
                foreach (var author in quote.Authors)
                {
                    Authors.Add(author.ApplicationUserId is { } userId
                        ? _members.FirstOrDefault(m => m.UserId == userId)
                          ?? new QuoteAuthorChoice(userId, author.DisplayName, endpoints.ResolveApiUrl(author.ApplicationUser?.ProfilePictureUrl))
                        : new QuoteAuthorChoice(null, author.DisplayName, null));
                }
            }
            OnPropertyChanged(nameof(HasAuthors));

            // Roles the quote has that aren't on offer stay, so saving doesn't drop them.
            var selected = quote?.VisibleToRoles ?? [];
            Roles.Clear();
            foreach (var name in (await rolesTask ?? []).Union(selected, StringComparer.Ordinal))
            {
                Roles.Add(new RoleChoice(name) { IsSelected = selected.Contains(name, StringComparer.Ordinal) });
            }
            OnPropertyChanged(nameof(HasRoles));
            HasLoaded = true;
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Loading the quote form ({Id}) failed", _id);
            await dialogs.AlertAsync(Texts.Error, Texts.LoadFailed);
            await navigator.CloseAsync();
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>The roles a quote can be limited to: those the setting lists, or all when it is empty (like the SPA).</summary>
    private async Task<IReadOnlyList<string>> LoadRolesAsync()
    {
        var roles = await api.GetRolesAsync(CancellationToken.None);
        var setting = await api.GetGlobalSettingAsync(QuotesViewModel.AllowedRolesSetting, CancellationToken.None);
        var allowed = (setting?.Value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return roles.Select(r => r.Name).Where(name => allowed.Length == 0 || allowed.Contains(name, StringComparer.Ordinal)).ToList();
    }

    private async Task<T?> LoadQuietlyAsync<T>(Func<Task<T>> load, string what) where T : class
    {
        try
        {
            return await load();
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            // The form works without them: typed names only, or no role limits to pick.
            logger.LogWarning(ex, "Loading the {What} for the quote form failed", what);
            return null;
        }
    }

    partial void OnAuthorQueryChanged(string value)
    {
        AuthorMatches.Clear();
        var query = value.Trim();
        if (query.Length == 0)
        {
            return;
        }
        var chosen = Authors.Select(a => a.UserId).OfType<string>().ToHashSet(StringComparer.Ordinal);
        foreach (var member in _members
                     .Where(m => !chosen.Contains(m.UserId!) && m.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase))
                     .Take(MaxAuthorMatches))
        {
            AuthorMatches.Add(member);
        }
    }

    [RelayCommand]
    private void AddAuthor(QuoteAuthorChoice member)
    {
        if (Authors.All(a => a.UserId != member.UserId))
        {
            Authors.Add(member);
            OnPropertyChanged(nameof(HasAuthors));
        }
        AuthorQuery = "";
    }

    /// <summary>The typed text as a name (someone without an account).</summary>
    [RelayCommand]
    private void AddTypedAuthor()
    {
        var name = AuthorQuery.Trim();
        if (name.Length == 0)
        {
            return;
        }
        if (!Authors.Any(a => a.UserId is null && string.Equals(a.Name, name, StringComparison.CurrentCultureIgnoreCase)))
        {
            Authors.Add(new QuoteAuthorChoice(null, name, null));
            OnPropertyChanged(nameof(HasAuthors));
        }
        AuthorQuery = "";
    }

    [RelayCommand]
    private void RemoveAuthor(QuoteAuthorChoice author)
    {
        Authors.Remove(author);
        OnPropertyChanged(nameof(HasAuthors));
    }

    /// <summary>The first problem with the form; null when it can be saved.</summary>
    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(Text))
        {
            return Texts.QuoteTextRequired;
        }
        if (Authors.Count == 0)
        {
            return Texts.QuoteAuthorsRequired;
        }
        return null;
    }

    private bool CanSave() => !IsSaving;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (Validate() is { } problem)
        {
            await dialogs.AlertAsync(Texts.Error, problem);
            return;
        }
        var authors = Authors
            .Select(a => new QuoteAuthorSave { ApplicationUserId = a.UserId, CustomName = a.UserId is null ? a.Name : null })
            .ToList();
        var roles = Roles.Where(r => r.IsSelected).Select(r => r.Name).ToList();
        // Midnight on the phone's day, like the SPA's date picker.
        var dateSaid = EventEditViewModel.ToUtc(DateSaid.Date, TimeSpan.Zero);

        IsSaving = true;
        try
        {
            if (_id is { } id)
            {
                await api.UpdateQuoteAsync(id, new QuoteSave { Text = Text.Trim(), DateSaid = dateSaid, Authors = authors, VisibleToRoles = roles },
                    CancellationToken.None);
                await dialogs.ToastAsync(Texts.QuoteSaved);
                await navigator.CloseAsync();
            }
            else
            {
                var created = await api.CreateQuoteAsync(new QuoteCreate
                {
                    Text = Text.Trim(),
                    DateSaid = dateSaid,
                    Authors = authors,
                    VisibleToRoles = roles,
                    SendNotification = SendNotification,
                }, CancellationToken.None);
                await dialogs.ToastAsync(Texts.QuoteSaved);
                await navigator.CloseAsync();
                await navigator.OpenAsync($"quotes/{created.Id}");
            }
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.BadRequest)
        {
            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Saving quote {Id} was refused: {Message}", _id, ex.Message);
            }
            await dialogs.AlertAsync(Texts.Error, string.IsNullOrWhiteSpace(ex.Message) ? Texts.QuoteSaveFailed : ex.Message);
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            logger.LogWarning(ex, "Saving quote {Id} failed", _id);
            await dialogs.AlertAsync(Texts.Error, Texts.QuoteSaveFailed);
        }
        finally
        {
            IsSaving = false;
        }
    }

    private static bool IsExpected(Exception ex) =>
        ex is ApiException or HttpRequestException or TaskCanceledException or System.Text.Json.JsonException;
}
