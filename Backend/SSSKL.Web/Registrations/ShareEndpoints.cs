using SSSKL.Infrastructure.Hosting;
using Mediator;
using Microsoft.Net.Http.Headers;
using SSSKL.Application.Features.Events.Queries.GetEventSharePage;
using SSSKL.Web.Services;

namespace SSSKL.Web.Registrations;

/// <summary>
/// Share links with a link preview: /share/events/{id}. WhatsApp and other link-preview crawlers don't run the
/// SPA's JavaScript, so the SPA and the app share these links: crawlers get a page with the event's Open Graph
/// tags (<see cref="LinkPreviewCrawlers"/>), people are redirected to the event in the SPA (or the app opens it:
/// it is one of the app's links). Outside /api because these are pages, not API; Front Door (and the Docker
/// image's Caddy) send /share to the API. /api/share/events/{id}, the first version (v3.19.1), keeps working.
/// </summary>
public static class ShareEndpoints
{
    public const string EventPrefix = "/share/events/";

    public static IEndpointRouteBuilder MapShareEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/share/events/{id:guid}", Event).AllowAnonymous().ExcludeFromDescription();
        app.MapGet("/api/share/events/{id:guid}", Event).AllowAnonymous().ExcludeFromDescription();
        return app;
    }

    internal static async Task<IResult> Event(Guid id, HttpContext context, ISender sender, IConfiguration configuration)
    {
        var site = SiteUrl.From(configuration);
        var response = context.Response;
        response.Headers.Vary = HeaderNames.UserAgent;

        if (LinkPreviewCrawlers.IsCrawler(context.Request.Headers.UserAgent))
        {
            var html = await sender.Send(new GetEventSharePageQuery(id, site, $"{site}{EventPrefix}{id}"), context.RequestAborted);
            if (html != null)
            {
                // Short, so an edited title or a new image shows up when the link is shared again. Private: a CDN
                // (Front Door) mustn't hand a crawler's page to people or the other way round.
                response.Headers.CacheControl = "private, max-age=600";
                return Results.Content(html, "text/html; charset=utf-8");
            }
        }

        response.Headers.CacheControl = "no-cache";
        return Results.Redirect($"{site}/events/{id}");
    }
}
