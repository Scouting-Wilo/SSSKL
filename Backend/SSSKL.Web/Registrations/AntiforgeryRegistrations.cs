using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.CookiePolicy;
using SSSKL.Web.Logging;

namespace SSSKL.Web.Registrations;

public static class AntiforgeryRegistrations
{
    /// <summary>The readable double-submit cookie the SPA echoes in the X-XSRF-TOKEN header.</summary>
    public const string XsrfCookieName = "XSRF-TOKEN";

    public static IServiceCollection AddAntiforgeryRegistrations(this IServiceCollection services, CookieSecurePolicy cookieSecurePolicy)
    {
        services.AddAntiforgery(o =>
        {
            o.HeaderName = "X-XSRF-TOKEN";
            o.SuppressXFrameOptionsHeader = true;
            o.Cookie.HttpOnly = true;
            o.Cookie.SecurePolicy = cookieSecurePolicy;
            o.Cookie.SameSite = SameSiteMode.Lax;
        });

        // Global cookie policy to enforce HttpOnly and secure cookies where possible.
        services.Configure<CookiePolicyOptions>(options =>
        {
            options.HttpOnly = HttpOnlyPolicy.Always;
            options.Secure = cookieSecurePolicy;
            options.MinimumSameSitePolicy = SameSiteMode.Lax;
            // Runs after the policy above: the double-submit XSRF-TOKEN is the one cookie scripts must read
            // (Angular copies it into the X-XSRF-TOKEN header). Forced HttpOnly, no header was ever sent.
            options.OnAppendCookie = context =>
            {
                if (context.CookieName == XsrfCookieName)
                {
                    context.CookieOptions.HttpOnly = false; // NOSONAR (S3330): must be readable, see above
                }
            };
        });

        return services;
    }

    // Issues a readable XSRF-TOKEN cookie that the frontend echoes back in the X-XSRF-TOKEN header.
    // Must run after UseAuthentication: the token is bound to the signed-in user, and validation
    // (UseCookieAntiforgeryValidation) compares it with that same user.
    public static IApplicationBuilder UseXsrfTokenCookie(this IApplicationBuilder app, bool secureCookie)
    {
        return app.Use(async (context, next) =>
        {
            // Skip antiforgery for blob image requests to avoid Set-Cookie headers that prevent CDN caching.
            // Also skip plain-HTTP requests when cookies must be Secure: antiforgery throws for those. Browsers
            // always arrive over HTTPS (forwarded headers); only platform probes such as App Service's warm-up
            // request (GET /robots933456.txt to the container) come in over HTTP, and they need no token.
            if (context.Request.Path.StartsWithSegments("/api/v1/blob") || (secureCookie && !context.Request.IsHttps))
            {
                await next(context);
                return;
            }

            var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();
            var tokens = antiforgery.GetAndStoreTokens(context);

            if (tokens.RequestToken != null)
            {
                context.Response.Cookies.Append(
                    XsrfCookieName,
                    tokens.RequestToken,
                    // Double-submit token: Angular must read it from JS, so it can't be HttpOnly
                    new CookieOptions // NOSONAR (S3330)
                    {
                        HttpOnly = false,
                        Secure = secureCookie || context.Request.IsHttps,
                        SameSite = SameSiteMode.Lax
                    });
            }

            await next(context);
        });
    }

    /// <summary>ProblemDetails <c>code</c> of the 400 a cookie-authenticated request without a valid X-XSRF-TOKEN gets.</summary>
    public const string AntiforgeryFailedCode = "antiforgery_failed";

    /// <summary>
    /// CSRF protection for the website's sign-in cookie: a state-changing request (not GET/HEAD/OPTIONS/TRACE)
    /// that the Identity cookie authenticated must carry a valid X-XSRF-TOKEN header (double submit of the
    /// XSRF-TOKEN cookie, bound to the user). Bearer requests (the mobile app) and anonymous requests are not
    /// checked: browsers never add a bearer header by themselves. UseAntiforgery only checks endpoints with
    /// antiforgery metadata (forms), so controllers and the identity endpoints need this.
    /// SignalR (/hubs) is skipped: its client sends no header, the hub has no methods and SameSite=Lax keeps the
    /// cookie off cross-site requests anyway. Run after UseAuthentication and UseXsrfTokenCookie, so a rejected
    /// request already carries a fresh token the client can retry with.
    /// </summary>
    public static IApplicationBuilder UseCookieAntiforgeryValidation(this IApplicationBuilder app)
    {
        return app.Use(async (context, next) =>
        {
            if (RequiresAntiforgery(context))
            {
                var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();
                if (!await antiforgery.IsRequestValidAsync(context))
                {
                    context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(AntiforgeryRegistrations))
                        .LogWarning("Rejected a cookie-authenticated {Method} {Path} without a valid antiforgery token", LogSanitizer.Clean(context.Request.Method), LogSanitizer.Clean(context.Request.Path));
                    var problem = Results.Problem(
                        title: "Invalid or missing antiforgery token",
                        detail: "Send the XSRF-TOKEN cookie's value in the X-XSRF-TOKEN header.",
                        statusCode: StatusCodes.Status400BadRequest,
                        extensions: new Dictionary<string, object?> { ["code"] = AntiforgeryFailedCode });
                    await problem.ExecuteAsync(context);
                    return;
                }
            }

            await next(context);
        });
    }

    // Sign-in endpoints start a new session and don't act on the current one (anonymous callers aren't checked
    // either), so a leftover cookie mustn't block them, e.g. a token login from a browser that has a cookie.
    private static readonly string[] SignInPaths =
    [
        "/api/v1/identity/login",
        "/api/v1/identity/PasskeyAssertion",
        "/api/v1/identity/cookie",
    ];

    private static bool RequiresAntiforgery(HttpContext context)
    {
        var request = context.Request;
        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) ||
            HttpMethods.IsOptions(request.Method) || HttpMethods.IsTrace(request.Method))
        {
            return false;
        }
        if (context.User.Identity?.IsAuthenticated != true || request.Path.StartsWithSegments("/hubs") ||
            SignInPaths.Any(path => request.Path.Equals(path, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }
        // The BearerOrCookie policy picks bearer for a Bearer header, the Identity cookie otherwise.
        string? authorization = request.Headers.Authorization;
        return authorization?.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) != true;
    }
}
