using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using SSSKL.Domain.Constants;
using SSSKL.Web.Logging;

namespace SSSKL.Web.Registrations;

public static class RateLimitingRegistrations
{
    // Anonymous identity endpoints that are worth brute-forcing or that send email.
    // Limits are per client IP and deliberately generous: the whole club often sits behind one NAT address.
    private static readonly string[] SignInPaths =
    [
        "/api/v1/identity/login",
        "/api/v1/identity/resetPassword",
        "/api/v1/identity/PasskeyAssertion",
    ];

    private static readonly string[] EmailPaths =
    [
        "/api/v1/identity/register",
        "/api/v1/identity/forgotPassword",
        "/api/v1/identity/resendConfirmationEmail",
    ];

    public static IServiceCollection AddRateLimitingRegistrations(this IServiceCollection services)
    {
        // Behind App Service / Caddy the client IP arrives in X-Forwarded-For. The proxy addresses are not
        // fixed, so trust the header but only its last hop (ForwardLimit = 1), which the proxy itself appends.
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        services.AddOptions<RateLimitingOptions>().BindConfiguration(RateLimitingOptions.SectionName);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString();
                }
                var logger = context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger(typeof(RateLimitingRegistrations));
                logger.LogWarning("Rate limit hit for {Method} {Path} from {RemoteIp} (user {UserId})",
                    LogSanitizer.Clean(context.HttpContext.Request.Method),
                    LogSanitizer.Clean(context.HttpContext.Request.Path), context.HttpContext.Connection.RemoteIpAddress,
                    LogSanitizer.Clean(context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "-"));
                return ValueTask.CompletedTask;
            };

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                var path = Normalize(context.Request.Path);
                var limits = context.RequestServices.GetRequiredService<IOptionsMonitor<RateLimitingOptions>>().CurrentValue;
                var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

                if (Matches(path, SignInPaths))
                {
                    return RateLimitPartition.GetFixedWindowLimiter("signin:" + ip, _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limits.SignInPermitLimit,
                        Window = TimeSpan.FromSeconds(limits.SignInWindowSeconds),
                        QueueLimit = 0
                    });
                }

                if (Matches(path, EmailPaths))
                {
                    return RateLimitPartition.GetFixedWindowLimiter("email:" + ip, _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limits.EmailPermitLimit,
                        Window = TimeSpan.FromSeconds(limits.EmailWindowSeconds),
                        QueueLimit = 0
                    });
                }

                return UserPartition(context, limits) ?? RateLimitPartition.GetNoLimiter("none");
            });
        });

        return services;
    }

    private const string PlacesPath = "/api/v1/events/places";

    /// <summary>
    /// Per-user limits for signed-in requests to the API (UseRateLimiter runs after UseAuthentication): writes
    /// (anything but GET/HEAD/OPTIONS, identity endpoints excepted) share a token bucket per user, larger for kiosk
    /// accounts; the place search (Google Places quota) has its own. Null when the request isn't limited.
    /// </summary>
    internal static RateLimitPartition<string>? UserPartition(HttpContext context, RateLimitingOptions limits)
    {
        var user = context.User;
        var path = context.Request.Path;
        if (user.Identity?.IsAuthenticated != true ||
            !path.StartsWithSegments("/api") ||
            path.StartsWithSegments("/api/v1/identity", StringComparison.OrdinalIgnoreCase))
            return null;

        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.Identity?.Name;
        if (string.IsNullOrEmpty(userId))
            return null;

        var method = context.Request.Method;
        if (HttpMethods.IsGet(method) && Normalize(path).Equals(PlacesPath, StringComparison.OrdinalIgnoreCase))
        {
            return TokenBucket("places:" + userId, limits.PlacesPermitLimit, limits.PlacesWindowSeconds);
        }

        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method))
            return null;

        return user.IsInRole(Roles.Kiosk)
            ? TokenBucket("write-kiosk:" + userId, limits.KioskWritePermitLimit, limits.WriteWindowSeconds)
            : TokenBucket("write:" + userId, limits.WritePermitLimit, limits.WriteWindowSeconds);
    }

    // A full bucket allows a burst of `permits`; it refills completely over the window.
    private static RateLimitPartition<string> TokenBucket(string key, int permits, int windowSeconds) =>
        RateLimitPartition.GetTokenBucketLimiter(key, _ => new TokenBucketRateLimiterOptions
        {
            TokenLimit = Math.Max(1, permits),
            TokensPerPeriod = Math.Max(1, permits),
            ReplenishmentPeriod = TimeSpan.FromSeconds(Math.Max(1, windowSeconds)),
            AutoReplenishment = true,
            QueueLimit = 0
        });

    private static bool Matches(PathString path, string[] candidates) =>
        candidates.Any(c => path.Equals(c, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The path without trailing slashes: routing sends <c>/identity/login/</c> to the same endpoint as
    /// <c>/identity/login</c>, so the limits must not tell them apart either.
    /// </summary>
    internal static PathString Normalize(PathString path)
    {
        var value = path.Value;
        if (string.IsNullOrEmpty(value) || !value.EndsWith('/')) return path;
        var trimmed = value.TrimEnd('/');
        return trimmed.Length == 0 ? new PathString("/") : new PathString(trimmed);
    }
}

/// <summary>
/// Per-IP limits for the anonymous identity endpoints and per-user limits for signed-in writes and the place
/// search, bound from the <c>RateLimiting</c> section. The defaults are the production values; test environments
/// raise them.
/// </summary>
public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public int SignInPermitLimit { get; set; } = 30;
    public int SignInWindowSeconds { get; set; } = 60;
    public int EmailPermitLimit { get; set; } = 10;
    public int EmailWindowSeconds { get; set; } = 300;

    /// <summary>Writes (POST/PUT/PATCH/DELETE to /api, identity excepted) per user per <see cref="WriteWindowSeconds"/>.</summary>
    public int WritePermitLimit { get; set; } = 60;
    /// <summary>Like <see cref="WritePermitLimit"/> for kiosk accounts, which order for the whole bar.</summary>
    public int KioskWritePermitLimit { get; set; } = 300;
    public int WriteWindowSeconds { get; set; } = 60;
    /// <summary>Place searches (<c>GET /api/v1/events/places</c>, Google quota) per user per <see cref="PlacesWindowSeconds"/>.</summary>
    public int PlacesPermitLimit { get; set; } = 30;
    public int PlacesWindowSeconds { get; set; } = 60;
}
