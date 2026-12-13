using SSSKL.Application.Features.Users;
using SSSKL.Contracts.Dto.Api.v1;
using SSSKL.Domain.Entities;

namespace SSSKL.Application.Features.Search;

public static class SearchMappings
{
    /// <summary>The longest quote snippet, in characters (without the ellipses).</summary>
    public const int SnippetLength = 120;

    public static SearchMemberDto ToSearchDto(this ApplicationUser u)
    {
        var dto = u.ToDto();
        return new SearchMemberDto(dto.Id, dto.UserName, dto.FullName, dto.ProfilePictureUrl);
    }

    public static SearchEventDto ToSearchDto(this Event e) =>
        new(e.Id, e.Title, e.StartDateTime, e.EndDateTime, e.LocationName);

    public static SearchQuoteDto ToSearchDto(this Quote q, string term) =>
        new(q.Id, Snippet(q.Text, term), q.DateSaid);

    public static SearchProductDto ToSearchDto(this Product p) => new(p.Id, p.Name, p.Price);

    /// <summary>
    /// <paramref name="text"/> on one line, cut to about <paramref name="maxLength"/> characters around the first match
    /// of <paramref name="term"/>, with "…" where it was cut.
    /// </summary>
    public static string Snippet(string text, string term, int maxLength = SnippetLength)
    {
        var flat = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (flat.Length <= maxLength)
        {
            return flat;
        }

        var match = flat.IndexOf(term, StringComparison.OrdinalIgnoreCase);
        // Keep a little context before the match; start at the beginning when it's near it.
        var start = match < 0 ? 0 : Math.Max(0, match - maxLength / 4);
        start = Math.Min(start, flat.Length - maxLength);
        if (start > 0)
        {
            var space = flat.IndexOf(' ', start);
            if (space >= 0 && space < Math.Max(match, start + 1)) start = space + 1;
        }

        var end = Math.Min(flat.Length, start + maxLength);
        var piece = flat[start..end].Trim();
        return (start > 0 ? "…" : "") + piece + (end < flat.Length ? "…" : "");
    }
}
