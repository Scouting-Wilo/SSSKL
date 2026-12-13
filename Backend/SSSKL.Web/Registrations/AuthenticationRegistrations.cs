using Microsoft.AspNetCore.Identity;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;
using SSSKL.Infrastructure.Persistence;

namespace SSSKL.Web.Registrations;

public static class AuthenticationRegistrations
{
    private const string BearerOrCookieScheme = "BearerOrCookie";

    /// <summary>
    /// The website's "remember me" cookie lives this long after the last request (sliding expiration), as long as the
    /// app's refresh tokens. Without "remember me" it is a session cookie.
    /// </summary>
    public static readonly TimeSpan CookieLifetime = TimeSpan.FromDays(180);

    /// <summary>
    /// <see cref="HttpContext.Items"/> key: set before a sign-in (e.g. passkey) whose Identity API has no
    /// isPersistent parameter to make the cookie persistent anyway.
    /// </summary>
    public const string PersistentSignInItem = "SSSKL.PersistentSignIn";

    public static IServiceCollection AddAuthenticationRegistrations(this IServiceCollection services, CookieSecurePolicy cookieSecurePolicy, string websiteDomain, IEnumerable<string>? extraPasskeyOrigins = null)
    {
        var authBuilder = services.AddAuthentication(options =>
        {
            // Policy scheme as default: forwards to bearer when an Authorization header is present,
            // otherwise falls back to the Identity cookie handler.
            options.DefaultScheme = BearerOrCookieScheme;
            options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
        });

        authBuilder.AddIdentityCookies();
        authBuilder.AddBearerToken(IdentityConstants.BearerScheme, options =>
        {
            options.RefreshTokenExpiration = TimeSpan.FromDays(180);
        });

        // Inspect the Authorization header at runtime to pick the correct handler.
        authBuilder.AddPolicyScheme(BearerOrCookieScheme, "Bearer or Cookie", options =>
        {
            options.ForwardDefaultSelector = context =>
            {
                string? authorization = context.Request.Headers.Authorization;
                if (authorization?.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) == true)
                    return IdentityConstants.BearerScheme;
                return IdentityConstants.ApplicationScheme;
            };
        });

        // The website signs in with this cookie (the mobile app with bearer tokens). HttpOnly, so scripts can't
        // steal the session; sliding, so a kiosk or a regular visitor stays signed in.
        services.ConfigureApplicationCookie(options =>
        {
            options.ExpireTimeSpan = CookieLifetime;
            options.SlidingExpiration = true;
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = cookieSecurePolicy;
            options.Cookie.SameSite = SameSiteMode.Lax;

            // For API paths, return 401/403 instead of redirecting to the login page.
            options.Events.OnRedirectToLogin = context => RedirectOrStatus(context.HttpContext, context.RedirectUri, StatusCodes.Status401Unauthorized);
            options.Events.OnRedirectToAccessDenied = context => RedirectOrStatus(context.HttpContext, context.RedirectUri, StatusCodes.Status403Forbidden);
            options.Events.OnSigningIn = context =>
            {
                if (context.HttpContext.Items.ContainsKey(PersistentSignInItem))
                {
                    context.Properties.IsPersistent = true;
                }
                return Task.CompletedTask;
            };
        });

        // How soon a cookie dies after "sign out everywhere", a password change or a reset (they change the
        // security stamp). The default is 30 minutes; every check is a database read, once per interval per session.
        services.AddOptions<SecurityStampValidatorOptions>().Configure<IConfiguration>((options, configuration) =>
            options.ValidationInterval = configuration.GetValue("Security:SecurityStampValidationInterval", TimeSpan.FromMinutes(5)));

        // External and two-factor cookies should also be HttpOnly and secure.
        services.ConfigureExternalCookie(options =>
        {
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = cookieSecurePolicy;
            options.Cookie.SameSite = SameSiteMode.Lax;
        });

        services.AddAuthorizationBuilder()
            .AddPolicy(Roles.Admin, policy => policy.RequireRole(Roles.Admin))
            .AddPolicy(Roles.Kiosk, policy => policy.RequireRole(Roles.Kiosk))
            .AddPolicy(Roles.User, policy => policy.RequireRole(Roles.User))
            .AddPolicy(Roles.Guest, policy => policy.RequireRole(Roles.Guest));

        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.SignIn.RequireConfirmedAccount = true;
                options.Stores.SchemaVersion = IdentitySchemaVersions.Version3;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders()
            .AddApiEndpoints();

        var passkeyOrigins = new PasskeyOriginPolicy(websiteDomain, extraPasskeyOrigins);
        services.Configure<IdentityPasskeyOptions>(options =>
        {
            options.ServerDomain = websiteDomain;
            // The SPA (Origin header) plus the mobile app's origins, see PasskeyOriginPolicy.
            options.ValidateOrigin = context => ValueTask.FromResult(passkeyOrigins.IsAllowed(context));
        });

        return services;
    }

    private static Task RedirectOrStatus(HttpContext context, string redirectUri, int apiStatusCode)
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = apiStatusCode;
            return Task.CompletedTask;
        }
        context.Response.Redirect(redirectUri);
        return Task.CompletedTask;
    }
}
