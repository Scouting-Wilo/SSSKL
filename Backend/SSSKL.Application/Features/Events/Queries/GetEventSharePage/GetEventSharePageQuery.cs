using Mediator;

namespace SSSKL.Application.Features.Events.Queries.GetEventSharePage;

/// <summary>
/// An event's share page: HTML with Open Graph tags for link previews (WhatsApp and the like). Null when the
/// event doesn't exist.
/// </summary>
/// <param name="WebsiteUrl">The site's origin, for the absolute links and image URLs the tags need.</param>
/// <param name="ShareUrl">The share link the crawler fetched.</param>
public sealed record GetEventSharePageQuery(Guid Id, string WebsiteUrl, string ShareUrl) : IRequest<string?>;
