using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using SSSKL.Application.Features.Events.Queries.GetEventSharePage;
using SSSKL.Web.Services;

namespace SSSKL.Web.Controllers;

/// <summary>
/// Share links with a link preview: /api/share/events/{id}. WhatsApp and other link-preview crawlers don't run
/// the SPA's JavaScript, and Azure Static Web Apps can't send its /events/{id} pages to the API, so the SPA and
/// the app share this URL instead. Crawlers get a page with the event's Open Graph tags; people are redirected
/// to the event in the SPA (or the app opens it: it is one of the app's links). Not versioned: it is a page,
/// not part of the API.
/// </summary>
[AllowAnonymous]
[Route("share")]
[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
public class ShareController(ISender sender, IConfiguration configuration) : ControllerBase
{
    [HttpGet("events/{id:guid}")]
    public async Task<IActionResult> Event(Guid id, CancellationToken cancellationToken)
    {
        var site = SiteUrl.From(configuration);
        Response.Headers.Vary = HeaderNames.UserAgent;

        if (LinkPreviewCrawlers.IsCrawler(Request.Headers.UserAgent))
        {
            var html = await sender.Send(new GetEventSharePageQuery(id, site, $"{site}/api/share/events/{id}"), cancellationToken);
            if (html != null)
            {
                // Short, so an edited title or a new image shows up when the link is shared again
                Response.Headers.CacheControl = "public, max-age=600";
                return Content(html, "text/html; charset=utf-8");
            }
        }

        Response.Headers.CacheControl = "no-cache";
        return Redirect($"{site}/events/{id}");
    }
}
