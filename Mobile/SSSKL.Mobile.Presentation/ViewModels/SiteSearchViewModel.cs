using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Core.Navigation;
using SSSKL.Mobile.Core.Services;
using SSSKL.Mobile.Domain.Models;
using SSSKL.Mobile.Presentation.Localization;
using SSSKL.Mobile.Presentation.Navigation;

namespace SSSKL.Mobile.Presentation.ViewModels;

/// <summary>A row of the search results. <see cref="Path"/> is the SPA-style route it opens.</summary>
public sealed record SearchHit(string Title, string? Detail, string Icon, string Path)
{
    /// <summary>The first row of its group (draws no divider above itself).</summary>
    public bool IsFirst { get; init; }
}

public sealed record SearchHitGroup
{
    public SearchHitGroup(string title, IEnumerable<SearchHit> hits)
    {
        Title = title;
        Hits = hits.Select((hit, index) => hit with { IsFirst = index == 0 }).ToList();
    }

    public string Title { get; }
    public IReadOnlyList<SearchHit> Hits { get; }
}

/// <summary>
/// The search bar at the top of the Meer tab, like the SPA header's search: members, events, quotes and products
/// from the API (after <see cref="SearchDelay"/> without typing) and the Meer menu's own entries.
/// A hit opens through <see cref="IAppNavigator.OpenAsync"/>, so <see cref="NativeRoutes"/> picks the native page.
/// </summary>
public sealed partial class SiteSearchViewModel(
    ISssklApi api,
    IAppNavigator navigator,
    TimeProvider time,
    ILogger<SiteSearchViewModel> logger) : ObservableObject
{
    public static readonly TimeSpan SearchDelay = TimeSpan.FromMilliseconds(250);

    /// <summary>The API's minimum; shorter queries only match menu entries.</summary>
    public const int MinSearchLength = 2;

    public const int Take = 5;

    private IReadOnlyList<MenuSection> _menu = [];
    private bool _isAdmin;
    private SearchResults? _results;
    private CancellationTokenSource? _search;

    public ObservableCollection<SearchHitGroup> Groups { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsActive), nameof(IsInactive))]
    public partial string Query { get; set; } = "";

    [ObservableProperty]
    public partial bool IsSearching { get; set; }

    /// <summary>Under the results: a hint, nothing found or an error; null shows nothing.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string? Message { get; set; }

    /// <summary>Something is typed: the page shows the results instead of the menu.</summary>
    public bool IsActive => !string.IsNullOrWhiteSpace(Query);

    public bool IsInactive => !IsActive;

    public bool HasMessage => Message is not null;

    /// <summary>The menu entries to match and whether products open the admin page (admins) or Kassa.</summary>
    public void SetMenu(IReadOnlyList<MenuSection> sections, bool isAdmin)
    {
        _menu = sections;
        _isAdmin = isAdmin;
        if (IsActive)
        {
            Show(Query.Trim(), _results, failed: false);
        }
    }

    partial void OnQueryChanged(string value)
    {
        // Cancel the previous search synchronously, so a newer keystroke always takes over at once.
        _search?.Cancel();
        _search?.Dispose();
        var search = _search = new CancellationTokenSource();
        _ = SearchAsync(value, search);
    }

    private async Task SearchAsync(string value, CancellationTokenSource search)
    {
        var query = value.Trim();
        if (query.Length < MinSearchLength)
        {
            _results = null;
            IsSearching = false;
            Show(query, null, failed: false);
            return;
        }

        // Menu entries show at once; the API's results follow after the delay.
        Show(query, null, failed: false, waiting: true);
        try
        {
            await Task.Delay(SearchDelay, time, search.Token);
            IsSearching = true;
            var results = await api.SearchAsync(query, Take, search.Token);
            if (search.IsCancellationRequested)
            {
                return;
            }
            _results = results;
            Show(query, results, failed: false);
        }
        catch (OperationCanceledException)
        {
            // A newer keystroke took over.
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or System.Text.Json.JsonException)
        {
            logger.LogWarning(ex, "Site search failed");
            _results = null;
            Show(query, null, failed: true);
        }
        finally
        {
            if (ReferenceEquals(search, _search))
            {
                IsSearching = false;
            }
        }
    }

    [RelayCommand]
    private Task OpenAsync(SearchHit hit) => navigator.OpenAsync(hit.Path);

    [RelayCommand]
    private void Clear() => Query = "";

    private void Show(string query, SearchResults? results, bool failed, bool waiting = false)
    {
        var groups = BuildGroups(query, results);
        Groups.Clear();
        foreach (var group in groups)
        {
            Groups.Add(group);
        }

        Message = query.Length == 0 ? null
            : failed ? Texts.SiteSearchFailed
            : query.Length < MinSearchLength ? (groups.Count == 0 ? Texts.SiteSearchHint : null)
            : waiting || groups.Count > 0 ? null
            : Texts.SiteSearchNoResults(query);
    }

    private List<SearchHitGroup> BuildGroups(string query, SearchResults? results)
    {
        var groups = new List<SearchHitGroup>();
        void Add(string title, IEnumerable<SearchHit> hits)
        {
            var list = hits.ToList();
            if (list.Count > 0)
            {
                groups.Add(new SearchHitGroup(title, list));
            }
        }

        Add(Texts.SiteSearchGroupPages, MatchMenu(_menu, query).Take(Take)
            .Select(m => new SearchHit(m.Entry.Title, m.Section, m.Entry.Icon, m.Entry.Path)));

        if (results is not null)
        {
            Add(Texts.SiteSearchGroupMembers, results.Members.Select(m =>
                new SearchHit(m.FullName, m.UserName, Icons.Users, NativeRoutes.UserProfilePath(m.Id))));
            Add(Texts.SiteSearchGroupEvents, results.Events.Select(e =>
                new SearchHit(e.Title, JoinDetail(Display.Date(e.StartDateTime), e.LocationName), Icons.Calendar, $"events/{e.Id}")));
            Add(Texts.SiteSearchGroupQuotes, results.Quotes.Select(q =>
                new SearchHit(q.Snippet, Display.Date(q.DateSaid), Icons.Message, $"quotes/{q.Id}")));
            Add(Texts.SiteSearchGroupProducts, results.Products.Select(p =>
                new SearchHit(p.Name, Display.Money(p.Price), Icons.Box, _isAdmin ? "admin/products" : "pos")));
        }
        return groups;
    }

    private static string JoinDetail(string first, string? second) =>
        string.IsNullOrWhiteSpace(second) ? first : $"{first} · {second}";

    /// <summary>Menu entries whose title contains the query (case and accents ignored), those starting with it first.</summary>
    internal static IEnumerable<(MenuEntry Entry, string Section)> MatchMenu(IEnumerable<MenuSection> sections, string query)
    {
        var q = Normalize(query);
        if (q.Length == 0)
        {
            return [];
        }
        return sections
            .SelectMany(s => s.Entries.Select(e => (Entry: e, Section: s.Title)))
            .Select(m => (Match: m, Index: Normalize(m.Entry.Title).IndexOf(q, StringComparison.Ordinal)))
            .Where(m => m.Index >= 0)
            .OrderBy(m => m.Index == 0 ? 0 : 1)
            .Select(m => m.Match);
    }

    internal static string Normalize(string text)
    {
        var decomposed = text.Trim().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(char.ToLowerInvariant(c));
            }
        }
        return builder.ToString();
    }
}
