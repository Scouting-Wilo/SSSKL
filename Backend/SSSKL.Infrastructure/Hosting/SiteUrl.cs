using Microsoft.Extensions.Configuration;

namespace SSSKL.Infrastructure.Hosting;

/// <summary>The SPA's origin from <c>WEBSITE_DOMAIN</c>, for absolute links to the site.</summary>
public static class SiteUrl
{
    public const string DefaultDomain = "ssskl.scoutingwilo.nl";

    /// <summary>
    /// The origin without a trailing slash: the domain as given when it has a scheme, http for a localhost dev
    /// domain and https otherwise.
    /// </summary>
    public static string From(IConfiguration configuration)
    {
        var domain = (configuration["WEBSITE_DOMAIN"] ?? DefaultDomain).Trim().TrimEnd('/');
        if (domain.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || domain.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return domain;
        return domain.StartsWith("localhost", StringComparison.OrdinalIgnoreCase)
            ? $"http://{domain}" // NOSONAR: only for a localhost dev domain; every other domain gets https
            : $"https://{domain}";
    }
}
