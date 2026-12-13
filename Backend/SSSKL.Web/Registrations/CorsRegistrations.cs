namespace SSSKL.Web.Registrations;

public static class CorsRegistrations
{
    public const string FrontendPolicy = "AllowFrontend";

    /// <summary>Registers the CORS policy that lets the site's own hosts call the API with credentials.</summary>
    /// <param name="allowLocalhost">Development and the test environments: the SPA's dev servers on localhost.</param>
    public static IServiceCollection AddCorsRegistrations(this IServiceCollection services, string websiteDomain, bool allowLocalhost = false)
    {
        // Production only lets the site's own hosts call the API with credentials. Localhost origins would let any page
        // served on a member's own machine read the API with their cookie.
        List<string> frontendOrigins =
        [
            $"https://{websiteDomain}",
            "https://sssklv2-app.azurewebsites.net",
            "https://ambitious-desert-07f83a203.2.azurestaticapps.net",
            "https://ssskl.ricardotill.nl"
        ];
        if (allowLocalhost)
        {
            frontendOrigins.AddRange(
            [
                "http://localhost:3000",
                "https://localhost:3000",
                "http://localhost:4200",
                "https://localhost:4200",
                "http://localhost:4300",
                "http://localhost:5173",
                "https://localhost:5173",
            ]);
        }

        return services.AddCors(options =>
        {
            options.AddPolicy(FrontendPolicy, policy =>
            {
                policy.WithOrigins(frontendOrigins.Distinct().ToArray())
                      .AllowAnyHeader()
                      .AllowAnyMethod()
                      .AllowCredentials();
            });
        });
    }
}
