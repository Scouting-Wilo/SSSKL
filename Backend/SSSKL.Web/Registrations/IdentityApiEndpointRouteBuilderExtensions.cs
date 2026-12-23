// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Azure.SignalR;
using Microsoft.Azure.SignalR.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using SSSKL.Application.Shared;
using SSSKL.Application.Features.Invites;
using SSSKL.Application.Features.Users.Commands.NotifyPendingRegistration;
using SSSKL.Contracts.Services;
using SSSKL.Domain.Constants;
using SSSKL.Domain.Entities;

namespace SSSKL.Web.Registrations;

/// <summary>
/// Provides extension methods for <see cref="IEndpointRouteBuilder"/> to add identity endpoints.
/// </summary>
public static class IdentityApiEndpointRouteBuilderExtensions
{
    // Validate the email address using DataAnnotations like the UserValidator does when RequireUniqueEmail = true.
    private static readonly EmailAddressAttribute _emailAddressAttribute = new();

    /// <summary>
    /// Add endpoints for registering, logging in, and logging out using ASP.NET Core Identity.
    /// </summary>
    /// <typeparam name="ApplicationUser">The type describing the user. This should match the generic parameter in <see cref="UserManager{TUser}"/>.</typeparam>
    /// <param name="endpoints">
    /// The <see cref="IEndpointRouteBuilder"/> to add the identity endpoints to.
    /// Call <see cref="EndpointRouteBuilderExtensions.MapGroup(IEndpointRouteBuilder, string)"/> to add a prefix to all the endpoints.
    /// </param>
    /// <returns>An <see cref="IEndpointConventionBuilder"/> to further customize the added endpoints.</returns>
    /// <summary>Validation error key when a change needs the password or an authenticator code.</summary>
    public const string ReauthenticationRequiredCode = "ReauthenticationRequired";

    public static IEndpointConventionBuilder MapSssklIdentityApi(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var timeProvider = endpoints.ServiceProvider.GetRequiredService<TimeProvider>();
        var bearerTokenOptions = endpoints.ServiceProvider.GetRequiredService<IOptionsMonitor<BearerTokenOptions>>();
        var emailSender = endpoints.ServiceProvider.GetRequiredService<IEmailSender<ApplicationUser>>();
        var configuration = endpoints.ServiceProvider.GetRequiredService<IConfiguration>();

        // We'll figure out a unique endpoint name based on the final route pattern during endpoint generation.
        string? confirmEmailEndpointName = null;

        var routeGroup = endpoints.MapGroup("");

        // NOTE: We cannot inject UserManager<TUser> directly because the TUser generic parameter is currently unsupported by RDG.
        // https://github.com/dotnet/aspnetcore/issues/47338
        routeGroup.MapPost("/register", async Task<Results<Ok, ValidationProblem>>
            ([FromBody] RegisterRequest registration, HttpContext context, [FromServices] IServiceProvider sp) =>
        {
            var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();

            if (!userManager.SupportsUserEmail)
            {
                throw new NotSupportedException($"{nameof(MapSssklIdentityApi)} requires a user store with email support.");
            }

            var userStore = sp.GetRequiredService<IUserStore<ApplicationUser>>();
            var emailStore = (IUserEmailStore<ApplicationUser>)userStore;
            var email = registration.Email;

            if (string.IsNullOrEmpty(email) || !_emailAddressAttribute.IsValid(email))
            {
                return CreateValidationProblem(IdentityResult.Failed(userManager.ErrorDescriber.InvalidEmail(email)));
            }

            // An invite link skips the admin's approval; one that no longer works is refused before the account
            // exists, so the member isn't left waiting by surprise.
            var inviteCode = string.IsNullOrWhiteSpace(registration.InviteCode) ? null : registration.InviteCode.Trim();
            var mediator = sp.GetRequiredService<Mediator.ISender>();
            if (inviteCode != null && !(await mediator.Send(new CheckInviteLinkQuery(inviteCode))).Valid)
            {
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["InviteCode"] = ["Deze uitnodigingslink is verlopen of werkt niet meer. Registreer zonder link; een beheerder keurt je account dan goed."]
                });
            }

            var user = new ApplicationUser();
            user.Name = registration.Name;
            user.Surname = registration.Surname;
            await userStore.SetUserNameAsync(user, registration.UserName, CancellationToken.None);

            await emailStore.SetEmailAsync(user, email, CancellationToken.None);
            var result = await userManager.CreateAsync(user, registration.Password);

            if (!result.Succeeded)
            {
                return CreateValidationProblem(result);
            }

            await userManager.AddToRoleAsync(user, Roles.Guest);
            if (inviteCode != null && await mediator.Send(new UseInviteLinkCommand(inviteCode, user.Id, user.FullName)))
            {
                // Approved straight away, like an admin giving the User role (email confirmation still needed).
                await userManager.AddToRoleAsync(user, Roles.User);
            }

            await SendConfirmationEmailAsync(user, userManager, context, email);
            return TypedResults.Ok();
        }).RequireTurnstile("register");

        routeGroup.MapPost("/login", async Task<Results<Ok<AccessTokenResponse>, EmptyHttpResult, ProblemHttpResult>>
            ([FromBody] LoginRequest login, [FromQuery] bool? useCookies, [FromQuery] bool? useSessionCookies, [FromServices] IServiceProvider sp) =>
        {
            var signInManager = sp.GetRequiredService<SignInManager<ApplicationUser>>();

            var useCookieScheme = (useCookies == true) || (useSessionCookies == true);
            var isPersistent = (useCookies == true) && (useSessionCookies != true);
            signInManager.AuthenticationScheme = useCookieScheme ? IdentityConstants.ApplicationScheme : IdentityConstants.BearerScheme;

            var result = await signInManager.PasswordSignInAsync(login.UserName, login.Password, isPersistent, lockoutOnFailure: true);

            if (result.RequiresTwoFactor)
            {
                if (!string.IsNullOrEmpty(login.TwoFactorCode))
                {
                    result = await signInManager.TwoFactorAuthenticatorSignInAsync(login.TwoFactorCode, isPersistent, rememberClient: isPersistent);
                }
                else if (!string.IsNullOrEmpty(login.TwoFactorRecoveryCode))
                {
                    result = await signInManager.TwoFactorRecoveryCodeSignInAsync(login.TwoFactorRecoveryCode);
                }
            }

            if (result.RequiresTwoFactor)
            {
                // Distinguish a step-up auth requirement from invalid credentials.
                return TypedResults.Problem(result.ToString(), statusCode: StatusCodes.Status403Forbidden);
            }

            if (!result.Succeeded)
            {
                return TypedResults.Problem(result.ToString(), statusCode: StatusCodes.Status401Unauthorized);
            }

            // The signInManager already produced the needed response in the form of a cookie or bearer token.
            return TypedResults.Empty;
        }).RequireTurnstile("login");

        // POST /logout: sign the user out. If using cookie authentication this will clear the authentication cookie.
        routeGroup.MapPost("/logout", async Task<Results<Ok, EmptyHttpResult>>
            ([FromQuery] bool? useCookies, [FromServices] IServiceProvider sp) =>
        {
            var signInManager = sp.GetRequiredService<SignInManager<ApplicationUser>>();

            // Ensure we sign out using the application cookie scheme when cookies are used.
            if (useCookies == true)
            {
                signInManager.AuthenticationScheme = IdentityConstants.ApplicationScheme;
            }

            await signInManager.SignOutAsync();
            return TypedResults.Ok();
        });

        routeGroup.MapPost("/refresh", async Task<Results<Ok<AccessTokenResponse>, UnauthorizedHttpResult, SignInHttpResult, ChallengeHttpResult>>
            ([FromBody] SssklRefreshRequest refreshRequest, [FromServices] IServiceProvider sp) =>
        {
            var signInManager = sp.GetRequiredService<SignInManager<ApplicationUser>>();

            // Only a refresh token can be refreshed. The website's cookie is never swapped for bearer tokens: that
            // would let a script in the page mint a long-lived token the HttpOnly cookie is there to prevent.
            if (string.IsNullOrEmpty(refreshRequest.RefreshToken))
            {
                return TypedResults.Challenge();
            }

            var refreshTokenProtector = bearerTokenOptions.Get(IdentityConstants.BearerScheme).RefreshTokenProtector;
            var refreshTicket = refreshTokenProtector.Unprotect(refreshRequest.RefreshToken);

            // Reject the /refresh attempt with a 401 if the token expired or the security stamp validation fails
            if (refreshTicket?.Properties?.ExpiresUtc is not { } expiresUtc ||
                timeProvider.GetUtcNow() >= expiresUtc ||
                await signInManager.ValidateSecurityStampAsync(refreshTicket.Principal) is not ApplicationUser u ||
                !await signInManager.CanSignInAsync(u) ||
                (signInManager.UserManager.SupportsUserLockout && await signInManager.UserManager.IsLockedOutAsync(u)))
            {
                return TypedResults.Challenge();
            }

            var principal = await signInManager.CreateUserPrincipalAsync(u);
            return TypedResults.SignIn(principal, authenticationScheme: IdentityConstants.BearerScheme);
        });

        // POST /cookie: swaps a refresh token for the website's sign-in cookie. The SPA used to keep bearer tokens in
        // localStorage; on its first start after the switch to cookies it calls this once, then deletes the tokens,
        // so nobody is signed out by the deploy. Validated like /refresh (expiry and security stamp).
        routeGroup.MapPost("/cookie", async Task<Results<Ok, ChallengeHttpResult>>
            ([FromBody] SssklRefreshRequest refreshRequest, [FromQuery] bool? useSessionCookies, [FromServices] IServiceProvider sp) =>
        {
            if (string.IsNullOrEmpty(refreshRequest.RefreshToken))
            {
                return TypedResults.Challenge();
            }

            var signInManager = sp.GetRequiredService<SignInManager<ApplicationUser>>();
            var refreshTokenProtector = bearerTokenOptions.Get(IdentityConstants.BearerScheme).RefreshTokenProtector;
            var refreshTicket = refreshTokenProtector.Unprotect(refreshRequest.RefreshToken);

            if (refreshTicket?.Properties?.ExpiresUtc is not { } expiresUtc ||
                timeProvider.GetUtcNow() >= expiresUtc ||
                await signInManager.ValidateSecurityStampAsync(refreshTicket.Principal) is not ApplicationUser user ||
                !await signInManager.CanSignInAsync(user) ||
                (signInManager.UserManager.SupportsUserLockout && await signInManager.UserManager.IsLockedOutAsync(user)))
            {
                return TypedResults.Challenge();
            }

            signInManager.AuthenticationScheme = IdentityConstants.ApplicationScheme;
            await signInManager.SignInAsync(user, isPersistent: useSessionCookies != true);
            return TypedResults.Ok();
        });

        routeGroup.MapGet("/confirmEmail", async Task<Results<ContentHttpResult, UnauthorizedHttpResult>>
            ([FromQuery] string userId, [FromQuery] string code, [FromQuery] string? changedEmail, [FromServices] IServiceProvider sp) =>
        {
            var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
            if (await userManager.FindByIdAsync(userId) is not { } user)
            {
                // We could respond with a 404 instead of a 401 like Identity UI, but that feels like unnecessary information.
                return TypedResults.Unauthorized();
            }

            try
            {
                code = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
            }
            catch (FormatException)
            {
                return TypedResults.Unauthorized();
            }

            IdentityResult result;

            if (string.IsNullOrEmpty(changedEmail))
            {
                var wasConfirmed = user.EmailConfirmed;
                result = await userManager.ConfirmEmailAsync(user, code);

                // A new registration: the admins approve it by giving the User role (admin users page).
                if (result.Succeeded && !wasConfirmed)
                {
                    await NotifyAdminsOfRegistrationAsync(sp, user.Id);
                }
            }
            else
            {
                // SSSKL's user names are chosen at registration and shown to other members, so the user name stays:
                // copying the address into it (as Identity UI does) would publish the address.
                var previousEmail = user.Email;
                result = await userManager.ChangeEmailAsync(user, changedEmail, code);

                if (result.Succeeded && !string.Equals(previousEmail, changedEmail, StringComparison.OrdinalIgnoreCase))
                {
                    // To the old address: that's where the real owner reads mail if someone else changed it.
                    await SecurityAlerts.SendAsync(sp, user, SecurityAlert.EmailChanged, previousEmail);
                }
            }

            if (!result.Succeeded)
            {
                return TypedResults.Unauthorized();
            }

            return TypedResults.Text("Thank you for confirming your email.");
        })
        .Add(endpointBuilder =>
        {
            var finalPattern = ((RouteEndpointBuilder)endpointBuilder).RoutePattern.RawText;
            confirmEmailEndpointName = $"{nameof(MapSssklIdentityApi)}-{finalPattern}";
            endpointBuilder.Metadata.Add(new EndpointNameMetadata(confirmEmailEndpointName));
        });

        routeGroup.MapPost("/resendConfirmationEmail", async Task<Ok>
            ([FromBody] ResendConfirmationEmailRequest resendRequest, HttpContext context, [FromServices] IServiceProvider sp) =>
        {
            var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
            if (await userManager.FindByEmailAsync(resendRequest.Email) is not { } user)
            {
                return TypedResults.Ok();
            }

            await SendConfirmationEmailAsync(user, userManager, context, resendRequest.Email);
            return TypedResults.Ok();
        }).RequireTurnstile("resend-confirmation");

        routeGroup.MapPost("/forgotPassword", async Task<Results<Ok, ValidationProblem>>
            ([FromBody] ForgotPasswordRequest resetRequest, [FromServices] IServiceProvider sp) =>
        {
            var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await userManager.FindByEmailAsync(resetRequest.Email);

            if (user is not null && await userManager.IsEmailConfirmedAsync(user))
            {
                var code = await userManager.GeneratePasswordResetTokenAsync(user);
                code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));

                var resetPasswordUrl = BuildFrontendUrl(configuration, "/reset-password", new Dictionary<string, string?>
                {
                    ["email"] = resetRequest.Email,
                    ["resetCode"] = code,
                });

                await emailSender.SendPasswordResetLinkAsync(user, resetRequest.Email, HtmlEncoder.Default.Encode(resetPasswordUrl));
            }

            // Don't reveal that the user does not exist or is not confirmed, so don't return a 200 if we would have
            // returned a 400 for an invalid code given a valid user email.
            return TypedResults.Ok();
        }).RequireTurnstile("forgot-password");

        routeGroup.MapPost("/resetPassword", async Task<Results<Ok, ValidationProblem>>
            ([FromBody] ResetPasswordRequest resetRequest, [FromServices] IServiceProvider sp) =>
        {
            var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();

            var user = await userManager.FindByEmailAsync(resetRequest.Email);

            if (user is null || !(await userManager.IsEmailConfirmedAsync(user)))
            {
                // Don't reveal that the user does not exist or is not confirmed, so don't return a 200 if we would have
                // returned a 400 for an invalid code given a valid user email.
                return CreateValidationProblem(IdentityResult.Failed(userManager.ErrorDescriber.InvalidToken()));
            }

            IdentityResult result;
            try
            {
                var code = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(resetRequest.ResetCode));
                result = await userManager.ResetPasswordAsync(user, code, resetRequest.NewPassword);
            }
            catch (FormatException)
            {
                result = IdentityResult.Failed(userManager.ErrorDescriber.InvalidToken());
            }

            if (!result.Succeeded)
            {
                return CreateValidationProblem(result);
            }

            await SecurityAlerts.SendAsync(sp, user, SecurityAlert.PasswordReset);
            return TypedResults.Ok();
        });

        var accountGroup = routeGroup.MapGroup("/manage").RequireAuthorization();

        accountGroup.MapPost("/2fa", async Task<Results<Ok<TwoFactorResponse>, ValidationProblem, NotFound>>
            (ClaimsPrincipal claimsPrincipal, [FromBody] SssklTwoFactorRequest tfaRequest, [FromServices] IServiceProvider sp) =>
        {
            var signInManager = sp.GetRequiredService<SignInManager<ApplicationUser>>();
            var userManager = signInManager.UserManager;
            if (await userManager.GetUserAsync(claimsPrincipal) is not { } user)
            {
                return TypedResults.NotFound();
            }

            var wasEnabled = await userManager.GetTwoFactorEnabledAsync(user);

            // Turning 2FA off, or replacing its key or recovery codes, needs the password (when the account has one) and
            // a second factor: a code from the authenticator, a recovery code or a passkey. Otherwise a stolen session
            // or password could quietly remove the second factor.
            var weakens = tfaRequest.Enable == false || tfaRequest.ResetSharedKey || tfaRequest.ResetRecoveryCodes;
            var mayWeaken = !wasEnabled ||
                            (await ConfirmsPasswordIfSetAsync(signInManager, user, tfaRequest.Password) &&
                             await ConfirmsSecondFactorAsync(signInManager, user, tfaRequest.TwoFactorCode, tfaRequest.PasskeyCredential));
            if (weakens && !mayWeaken)
            {
                return CreateValidationProblem(ReauthenticationRequiredCode,
                    "Confirm with your password and a code from your authenticator app, a recovery code or a passkey to change two-factor authentication.");
            }

            if (tfaRequest.Enable == true)
            {
                if (tfaRequest.ResetSharedKey)
                {
                    return CreateValidationProblem("CannotResetSharedKeyAndEnable",
                        "Resetting the 2fa shared key must disable 2fa until a 2fa token based on the new shared key is validated.");
                }

                if (string.IsNullOrEmpty(tfaRequest.TwoFactorCode))
                {
                    return CreateValidationProblem("RequiresTwoFactor",
                        "No 2fa token was provided by the request. A valid 2fa token is required to enable 2fa.");
                }

                if (!await userManager.VerifyTwoFactorTokenAsync(user, userManager.Options.Tokens.AuthenticatorTokenProvider, tfaRequest.TwoFactorCode))
                {
                    return CreateValidationProblem("InvalidTwoFactorCode",
                        "The 2fa token provided by the request was invalid. A valid 2fa token is required to enable 2fa.");
                }

                await userManager.SetTwoFactorEnabledAsync(user, true);
            }
            else if (mayWeaken && (tfaRequest.Enable == false || tfaRequest.ResetSharedKey))
            {
                await userManager.SetTwoFactorEnabledAsync(user, false);
            }

            if (mayWeaken && tfaRequest.ResetSharedKey)
            {
                await userManager.ResetAuthenticatorKeyAsync(user);
            }

            string[]? recoveryCodes = null;
            if ((mayWeaken && tfaRequest.ResetRecoveryCodes) || (tfaRequest.Enable == true && await userManager.CountRecoveryCodesAsync(user) == 0))
            {
                var recoveryCodesEnumerable = await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
                recoveryCodes = recoveryCodesEnumerable?.ToArray();
            }

            if (tfaRequest.ForgetMachine)
            {
                await signInManager.ForgetTwoFactorClientAsync();
            }

            var isEnabled = await userManager.GetTwoFactorEnabledAsync(user);
            if (isEnabled != wasEnabled)
            {
                await SecurityAlerts.SendAsync(sp, user, isEnabled ? SecurityAlert.TwoFactorEnabled : SecurityAlert.TwoFactorDisabled);
                if (!isEnabled)
                {
                    await SecurityAlerts.AlertAdminsIfAdminAsync(sp, userManager, user, AdminSecondFactorChange.TwoFactorDisabled);
                }
            }
            else if (tfaRequest.ResetRecoveryCodes && recoveryCodes is not null)
            {
                await SecurityAlerts.SendAsync(sp, user, SecurityAlert.RecoveryCodesReset);
            }

            // The shared key is the authenticator's secret: whoever has it can make codes. It is only needed to set 2FA
            // up, so it is only handed out while 2FA is off. Otherwise a stolen session alone would be the "second factor".
            var key = string.Empty;
            if (!isEnabled)
            {
                key = await userManager.GetAuthenticatorKeyAsync(user) ?? string.Empty;
                if (string.IsNullOrEmpty(key))
                {
                    await userManager.ResetAuthenticatorKeyAsync(user);
                    key = await userManager.GetAuthenticatorKeyAsync(user);

                    if (string.IsNullOrEmpty(key))
                    {
                        throw new NotSupportedException("The user manager must produce an authenticator key after reset.");
                    }
                }
            }

            return TypedResults.Ok(new TwoFactorResponse
            {
                SharedKey = key,
                RecoveryCodes = recoveryCodes,
                RecoveryCodesLeft = recoveryCodes?.Length ?? await userManager.CountRecoveryCodesAsync(user),
                IsTwoFactorEnabled = isEnabled,
                IsMachineRemembered = await signInManager.IsTwoFactorClientRememberedAsync(user),
            });
        });

        accountGroup.MapGet("/info", async Task<Results<Ok<SssklInfoResponse>, ValidationProblem, NotFound>>
            (ClaimsPrincipal claimsPrincipal, [FromServices] IServiceProvider sp) =>
        {
            var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
            if (await userManager.GetUserAsync(claimsPrincipal) is not { } user)
            {
                return TypedResults.NotFound();
            }

            return TypedResults.Ok(await CreateInfoResponseAsync(user, userManager));
        });

        accountGroup.MapPost("/info", async Task<Results<Ok<SssklInfoResponse>, ValidationProblem, NotFound>>
            (ClaimsPrincipal claimsPrincipal, [FromBody] SssklInfoRequest infoRequest, HttpContext context, [FromServices] IServiceProvider sp) =>
        {
            var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
            if (await userManager.GetUserAsync(claimsPrincipal) is not { } user)
            {
                return TypedResults.NotFound();
            }

            if (!string.IsNullOrEmpty(infoRequest.NewEmail) && !_emailAddressAttribute.IsValid(infoRequest.NewEmail))
            {
                return CreateValidationProblem(IdentityResult.Failed(userManager.ErrorDescriber.InvalidEmail(infoRequest.NewEmail)));
            }

            var changesEmail = !string.IsNullOrEmpty(infoRequest.NewEmail) && infoRequest.NewEmail != await userManager.GetEmailAsync(user);
            if (changesEmail)
            {
                // A new address can reset the password, so changing it needs the current password, not just a session.
                // An account without a password (passkeys only) confirms with one of its passkeys instead.
                var signInManager = sp.GetRequiredService<SignInManager<ApplicationUser>>();
                var confirmed = await userManager.HasPasswordAsync(user)
                    ? await ConfirmsPasswordAsync(signInManager, user, infoRequest.OldPassword)
                    : await ConfirmsOwnerAsync(signInManager, user, null, infoRequest.TwoFactorCode, infoRequest.PasskeyCredential);
                if (!confirmed)
                {
                    return CreateValidationProblem(ReauthenticationRequiredCode,
                        "Enter your current password (or confirm with a passkey) to change your email address.");
                }
            }

            if (!string.IsNullOrEmpty(infoRequest.NewPassword))
            {
                if (string.IsNullOrEmpty(infoRequest.OldPassword))
                {
                    return CreateValidationProblem("OldPasswordRequired",
                        "The old password is required to set a new password. If the old password is forgotten, use /resetPassword.");
                }

                var changePasswordResult = await userManager.ChangePasswordAsync(user, infoRequest.OldPassword, infoRequest.NewPassword);
                if (!changePasswordResult.Succeeded)
                {
                    return CreateValidationProblem(changePasswordResult);
                }

                await SecurityAlerts.SendAsync(sp, user, SecurityAlert.PasswordChanged);
            }

            if (!string.IsNullOrEmpty(infoRequest.NewEmail))
            {
                var email = await userManager.GetEmailAsync(user);

                if (email != infoRequest.NewEmail)
                {
                    await SendConfirmationEmailAsync(user, userManager, context, infoRequest.NewEmail, isChange: true);
                }
            }

            return TypedResults.Ok(await CreateInfoResponseAsync(user, userManager));
        });

        // True when the password is right; wrong ones count towards lockout.
        static async Task<bool> ConfirmsPasswordAsync(SignInManager<ApplicationUser> signInManager, ApplicationUser user, string? password) =>
            !string.IsNullOrEmpty(password) &&
            (await signInManager.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true)).Succeeded;

        // True when the account has no password, otherwise when the given one is right.
        static async Task<bool> ConfirmsPasswordIfSetAsync(SignInManager<ApplicationUser> signInManager, ApplicationUser user, string? password) =>
            !await signInManager.UserManager.HasPasswordAsync(user) || await ConfirmsPasswordAsync(signInManager, user, password);

        // True for a valid authenticator code, an unused recovery code (which is used up) or an assertion of one of
        // the user's own passkeys (options from GET PasskeyRequestOptions). A failed attempt counts towards lockout.
        // Codes only count while 2FA is on: an authenticator key that was never confirmed proves nothing.
        static async Task<bool> ConfirmsSecondFactorAsync(SignInManager<ApplicationUser> signInManager, ApplicationUser user,
            string? twoFactorCode, JsonElement? passkeyCredential)
        {
            var userManager = signInManager.UserManager;
            if (await userManager.IsLockedOutAsync(user))
            {
                return false;
            }

            var code = twoFactorCode?.Replace(" ", string.Empty).Replace("-", string.Empty);
            if (!string.IsNullOrEmpty(code))
            {
                if (await userManager.GetTwoFactorEnabledAsync(user) &&
                    (await userManager.VerifyTwoFactorTokenAsync(user, userManager.Options.Tokens.AuthenticatorTokenProvider, code) ||
                     (await userManager.RedeemTwoFactorRecoveryCodeAsync(user, twoFactorCode!.Trim())).Succeeded))
                {
                    return true;
                }
            }
            else if (passkeyCredential is { ValueKind: JsonValueKind.Object } credential)
            {
                var assertion = await signInManager.PerformPasskeyAssertionAsync(credential.GetRawText());
                if (assertion.Succeeded && assertion.User.Id == user.Id)
                {
                    // Keeps the sign count up to date, like a passkey sign-in does.
                    await userManager.AddOrUpdatePasskeyAsync(user, assertion.Passkey);
                    return true;
                }
            }

            await userManager.AccessFailedAsync(user);
            return false;
        }

        // Confirms that the person behind a session is the account's owner, before a change that would let a stolen
        // session keep the account (adding a passkey, a passkey-only account's new email address): the password when
        // the account has one, plus a second factor (authenticator or recovery code, or one of the user's passkeys) when
        // 2FA is on or there is no password. An account with none of these has nothing to confirm with.
        static async Task<bool> ConfirmsOwnerAsync(SignInManager<ApplicationUser> signInManager, ApplicationUser user,
            string? password, string? twoFactorCode, JsonElement? passkeyCredential)
        {
            var userManager = signInManager.UserManager;
            var hasPassword = await userManager.HasPasswordAsync(user);
            if (hasPassword && !await ConfirmsPasswordAsync(signInManager, user, password))
            {
                return false;
            }

            var twoFactorEnabled = await userManager.GetTwoFactorEnabledAsync(user);
            if (hasPassword && !twoFactorEnabled)
            {
                return true;
            }

            if (!hasPassword && !twoFactorEnabled && (await userManager.GetPasskeysAsync(user)).Count == 0)
            {
                return true;
            }

            return await ConfirmsSecondFactorAsync(signInManager, user, twoFactorCode, passkeyCredential);
        }

        async Task SendConfirmationEmailAsync(ApplicationUser user, UserManager<ApplicationUser> userManager, HttpContext context, string email, bool isChange = false)
        {
            if (confirmEmailEndpointName is null)
            {
                throw new NotSupportedException("No email confirmation endpoint was registered!");
            }

            var code = isChange
                ? await userManager.GenerateChangeEmailTokenAsync(user, email)
                : await userManager.GenerateEmailConfirmationTokenAsync(user);
            code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));

            var userId = await userManager.GetUserIdAsync(user);
            var routeValues = new RouteValueDictionary()
            {
                ["userId"] = userId,
                ["code"] = code,
            };

            if (isChange)
            {
                // This is validated by the /confirmEmail endpoint on change.
                routeValues.Add("changedEmail", email);
            }

            var confirmEmailUrl = BuildFrontendUrl(configuration, "/confirm-email", routeValues.ToDictionary(
                static pair => pair.Key,
                static pair => pair.Value?.ToString()));

            await emailSender.SendConfirmationLinkAsync(user, email, HtmlEncoder.Default.Encode(confirmEmailUrl));
        }

        // --- Passkey Endpoints ---
         // A new passkey is a way in that outlives a password change and "sign out everywhere", so the options (and with
         // them the attestation PasskeyCreation checks) are only handed out after the owner confirms: the password, plus a
         // second factor when 2FA is on or the account has no password (see ConfirmsOwnerAsync). The GET without a body
         // only still works for an account with nothing to confirm with.
         routeGroup.MapGet("/PasskeyCreationOptions", async Task<Results<ContentHttpResult, UnauthorizedHttpResult, ValidationProblem>>
             (ClaimsPrincipal claimsPrincipal, [FromServices] IServiceProvider sp) =>
         {
             var signInManager = sp.GetRequiredService<SignInManager<ApplicationUser>>();
             if (await signInManager.UserManager.GetUserAsync(claimsPrincipal) is not { } user)
             {
                 return TypedResults.Unauthorized();
             }

             if (!await ConfirmsOwnerAsync(signInManager, user, null, null, null))
             {
                 return PasskeyReauthenticationProblem();
             }

             return await PasskeyCreationOptionsAsync(signInManager, user);
         }).RequireAuthorization();

         routeGroup.MapPost("/PasskeyCreationOptions", async Task<Results<ContentHttpResult, UnauthorizedHttpResult, ValidationProblem>>
             (ClaimsPrincipal claimsPrincipal, [FromBody] SssklReauthenticationRequest request, [FromServices] IServiceProvider sp) =>
         {
             var signInManager = sp.GetRequiredService<SignInManager<ApplicationUser>>();
             if (await signInManager.UserManager.GetUserAsync(claimsPrincipal) is not { } user)
             {
                 return TypedResults.Unauthorized();
             }

             if (!await ConfirmsOwnerAsync(signInManager, user, request.Password, request.TwoFactorCode, request.PasskeyCredential))
             {
                 return PasskeyReauthenticationProblem();
             }

             return await PasskeyCreationOptionsAsync(signInManager, user);
         }).RequireAuthorization();

         static ValidationProblem PasskeyReauthenticationProblem() =>
             CreateValidationProblem(ReauthenticationRequiredCode,
                 "Confirm with your password (and a code or passkey when two-factor authentication is on) to add a passkey.");

         static async Task<ContentHttpResult> PasskeyCreationOptionsAsync(SignInManager<ApplicationUser> signInManager, ApplicationUser user)
         {
             var entity = new PasskeyUserEntity {
                 Id = user.Id,
                 Name = user.UserName ?? user.Email ?? "Unknown",
                 DisplayName = $"{user.Name} {user.Surname}".Trim()
             };
             var options = await signInManager.MakePasskeyCreationOptionsAsync(entity);
             return TypedResults.Content(options, "application/json");
         }

          routeGroup.MapPost("/PasskeyCreation", async Task<Results<Ok, ValidationProblem, UnauthorizedHttpResult, ProblemHttpResult>>
              (ClaimsPrincipal claimsPrincipal, [FromBody] CreatePasskeyRequest request, [FromServices] IServiceProvider sp) =>
          {
              var credentialJson = request.Credential.GetRawText();
             var signInManager = sp.GetRequiredService<SignInManager<ApplicationUser>>();
             var userManager = signInManager.UserManager;
             if (await userManager.GetUserAsync(claimsPrincipal) is not { } user)
             {
                 return TypedResults.Unauthorized();
             }

             var passkeyResult = await signInManager.PerformPasskeyAttestationAsync(credentialJson);
             if (passkeyResult.Passkey is null)
             {
                 // No user name or payload in the log: both are personal data, and the failure says what went wrong.
                 sp.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(IdentityApiEndpointRouteBuilderExtensions))
                     .LogWarning("Passkey attestation failed: {Failure}", passkeyResult.Failure?.Message);
                 return TypedResults.Problem(passkeyResult.Failure?.Message ?? "Passkey attestation failed.", statusCode: StatusCodes.Status400BadRequest);
             }

             if (!string.IsNullOrWhiteSpace(request.Name))
             {
                 passkeyResult.Passkey.Name = request.Name;
             }

             var result = await userManager.AddOrUpdatePasskeyAsync(user, passkeyResult.Passkey);
             if (!result.Succeeded)
             {
                 return CreateValidationProblem(result);
             }

             await SecurityAlerts.SendAsync(sp, user, SecurityAlert.PasskeyAdded);
             return TypedResults.Ok();
         }).RequireAuthorization();

         routeGroup.MapGet("/PasskeyRequestOptions", async Task<Results<ContentHttpResult, NotFound>>
             ([FromQuery] string? userName, [FromServices] IServiceProvider sp) =>
         {
             var signInManager = sp.GetRequiredService<SignInManager<ApplicationUser>>();
             var userManager = signInManager.UserManager;
             try
             {
                 // Without a user name the options allow any passkey of this site (discoverable credentials);
                 // PasskeyAssertion then finds the user from the passkey's user handle. The mobile app uses this.
                 ApplicationUser? user = null;
                 if (!string.IsNullOrWhiteSpace(userName))
                 {
                     user = await userManager.FindByNameAsync(userName);
                     if (user is null)
                     {
                         return TypedResults.NotFound();
                     }
                 }

                 var options = await signInManager.MakePasskeyRequestOptionsAsync(user);
                 return TypedResults.Content(options, "application/json");
             }
             catch (Exception ex) when (ex is not OperationCanceledException)
             {
                 // Never tell an anonymous caller why: an unknown user and a failure look the same
                 return TypedResults.NotFound();
             }
         });

          routeGroup.MapPost("/PasskeyAssertion", async Task<Results<Ok<AccessTokenResponse>, EmptyHttpResult, ProblemHttpResult>>
              ([FromBody] JsonElement assertion, [FromQuery] bool? useCookies, [FromQuery] bool? useSessionCookies, HttpContext context, [FromServices] IServiceProvider sp) =>
          {
              var assertionJson = assertion.GetRawText();
             var signInManager = sp.GetRequiredService<SignInManager<ApplicationUser>>();
             var useCookieScheme = (useCookies == true) || (useSessionCookies == true);
             signInManager.AuthenticationScheme = useCookieScheme ? IdentityConstants.ApplicationScheme : IdentityConstants.BearerScheme;
             if (useCookies == true && useSessionCookies != true)
             {
                 // PasskeySignInAsync has no isPersistent; the cookie's OnSigningIn makes it persistent.
                 context.Items[AuthenticationRegistrations.PersistentSignInItem] = true;
             }

             var result = await signInManager.PasskeySignInAsync(assertionJson);

             if (!result.Succeeded)
             {
                 return TypedResults.Problem(result.ToString(), statusCode: StatusCodes.Status401Unauthorized);
             }

             return TypedResults.Empty;
         });

         accountGroup.MapGet("/Passkeys", async Task<Results<Ok<IEnumerable<PasskeyDto>>, UnauthorizedHttpResult>>
             (ClaimsPrincipal claimsPrincipal, [FromServices] IServiceProvider sp) =>
         {
             var signInManager = sp.GetRequiredService<SignInManager<ApplicationUser>>();
             var userManager = signInManager.UserManager;
             if (await userManager.GetUserAsync(claimsPrincipal) is not { } user)
             {
                 return TypedResults.Unauthorized();
             }

             var passkeys = await userManager.GetPasskeysAsync(user);
             var dtos = passkeys.Select(p => new PasskeyDto
             {
                 CredentialIdBase64 = WebEncoders.Base64UrlEncode(p.CredentialId),
                 DisplayName = p.Name,
                 CreatedAt = p.CreatedAt
             });

             return TypedResults.Ok(dtos);
         });

         accountGroup.MapPost("/DeletePasskey", async Task<Results<NoContent, NotFound, UnauthorizedHttpResult>>
             (ClaimsPrincipal claimsPrincipal, [FromBody] DeletePasskeyRequest request, [FromServices] IServiceProvider sp) =>
         {
             var signInManager = sp.GetRequiredService<SignInManager<ApplicationUser>>();
             var userManager = signInManager.UserManager;
             if (await userManager.GetUserAsync(claimsPrincipal) is not { } user)
             {
                 return TypedResults.Unauthorized();
             }

             var credentialId = WebEncoders.Base64UrlDecode(request.CredentialIdBase64);
             var result = await userManager.RemovePasskeyAsync(user, credentialId);
             if (!result.Succeeded)
             {
                 return TypedResults.NotFound();
             }

             await SecurityAlerts.SendAsync(sp, user, SecurityAlert.PasskeyRemoved);
             await SecurityAlerts.AlertAdminsIfAdminAsync(sp, userManager, user, AdminSecondFactorChange.LastPasskeyRemoved);
             return TypedResults.NoContent();
         });

         return new IdentityEndpointsConventionBuilder(routeGroup);
    }

    /// <summary>Best effort: a failing notification must not fail the email confirmation.</summary>
    private static async Task NotifyAdminsOfRegistrationAsync(IServiceProvider sp, string userId)
    {
        try
        {
            await sp.GetRequiredService<Mediator.ISender>().Send(new NotifyPendingRegistrationCommand(userId));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            sp.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(IdentityApiEndpointRouteBuilderExtensions))
                .LogError(ex, "Notifying the admins of a new registration failed");
        }
    }

    private static ValidationProblem CreateValidationProblem(string errorCode, string errorDescription) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> {
            { errorCode, [errorDescription] }
        });

    private static string BuildFrontendUrl(IConfiguration configuration, string path, IReadOnlyDictionary<string, string?> queryValues)
    {
        var websiteDomain = configuration["WEBSITE_DOMAIN"] ?? "localhost";

        var trimmedDomain = websiteDomain.Trim().TrimEnd('/');
        if (!trimmedDomain.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !trimmedDomain.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            trimmedDomain = trimmedDomain.StartsWith("localhost", StringComparison.OrdinalIgnoreCase)
                ? $"http://{trimmedDomain}" // NOSONAR: only for a localhost dev domain; every other domain gets https
                : $"https://{trimmedDomain}";
        }

        var query = new Dictionary<string, string?>();
        foreach (var pair in queryValues.Where(pair => !string.IsNullOrEmpty(pair.Value)))
        {
            query[pair.Key] = pair.Value;
        }

        return QueryHelpers.AddQueryString($"{trimmedDomain}{path}", query);
    }

    private static ValidationProblem CreateValidationProblem(IdentityResult result)
    {
        // We expect a single error code and description in the normal case.
        // This could be golfed with GroupBy and ToDictionary, but perf! :P
        Debug.Assert(!result.Succeeded);
        var errorDictionary = new Dictionary<string, string[]>(1);

        foreach (var error in result.Errors)
        {
            string[] newDescriptions;

            if (errorDictionary.TryGetValue(error.Code, out var descriptions))
            {
                newDescriptions = new string[descriptions.Length + 1];
                Array.Copy(descriptions, newDescriptions, descriptions.Length);
                newDescriptions[descriptions.Length] = error.Description;
            }
            else
            {
                newDescriptions = [error.Description];
            }

            errorDictionary[error.Code] = newDescriptions;
        }

        return TypedResults.ValidationProblem(errorDictionary);
    }

    private static async Task<SssklInfoResponse> CreateInfoResponseAsync<TUser>(TUser user, UserManager<TUser> userManager)
        where TUser : class
    {
        return new()
        {
            Email = await userManager.GetEmailAsync(user) ?? throw new NotSupportedException("Users must have an email."),
            IsEmailConfirmed = await userManager.IsEmailConfirmedAsync(user),
            HasPassword = await userManager.HasPasswordAsync(user),
        };
    }

    // Wrap RouteGroupBuilder with a non-public type to avoid a potential future behavioral breaking change.
    private sealed class IdentityEndpointsConventionBuilder(RouteGroupBuilder inner) : IEndpointConventionBuilder
    {
        private IEndpointConventionBuilder InnerAsConventionBuilder => inner;

        public void Add(Action<EndpointBuilder> convention) => InnerAsConventionBuilder.Add(convention);
        public void Finally(Action<EndpointBuilder> finallyConvention) => InnerAsConventionBuilder.Finally(finallyConvention);
    }

    [AttributeUsage(AttributeTargets.Parameter)]
    private sealed class FromBodyAttribute : Attribute, IFromBodyMetadata
    {
    }

    [AttributeUsage(AttributeTargets.Parameter)]
    private sealed class FromServicesAttribute : Attribute, IFromServiceMetadata
    {
    }

    [AttributeUsage(AttributeTargets.Parameter)]
    private sealed class FromQueryAttribute : Attribute, IFromQueryMetadata
    {
        public string? Name => null;
    }
}


/// <summary>
/// Identity's <see cref="TwoFactorRequest"/> plus <see cref="Password"/> and <see cref="PasskeyCredential"/>: turning 2FA
/// off or resetting its key or recovery codes needs the password (when the account has one) and <c>TwoFactorCode</c>
/// (an authenticator or recovery code) or a passkey assertion.
/// </summary>
public sealed class SssklTwoFactorRequest
{
    public bool? Enable { get; init; }
    public string? TwoFactorCode { get; init; }
    public bool ResetSharedKey { get; init; }
    public bool ResetRecoveryCodes { get; init; }
    public bool ForgetMachine { get; init; }
    public string? Password { get; init; }

    /// <summary>A passkey assertion (WebAuthn JSON) answering the options of <c>GET PasskeyRequestOptions</c>.</summary>
    public JsonElement? PasskeyCredential { get; init; }
}

/// <summary>
/// Confirms the account's owner before a sensitive change (adding a passkey): the password when the account has one,
/// and <c>TwoFactorCode</c> (authenticator or recovery code) or <c>PasskeyCredential</c> when 2FA is on or there is no
/// password.
/// </summary>
public sealed class SssklReauthenticationRequest
{
    public string? Password { get; init; }
    public string? TwoFactorCode { get; init; }

    /// <summary>A passkey assertion (WebAuthn JSON) answering the options of <c>GET PasskeyRequestOptions</c>.</summary>
    public JsonElement? PasskeyCredential { get; init; }
}

/// <summary>
/// Identity's InfoRequest plus a second factor: an account without a password confirms a new email address with
/// <c>PasskeyCredential</c> (or <c>TwoFactorCode</c> when 2FA is on) instead of <c>OldPassword</c>.
/// </summary>
public sealed class SssklInfoRequest
{
    public string? NewEmail { get; init; }
    public string? NewPassword { get; init; }
    public string? OldPassword { get; init; }
    public string? TwoFactorCode { get; init; }
    public JsonElement? PasskeyCredential { get; init; }
}

/// <summary>
/// Identity's InfoResponse plus <see cref="HasPassword"/>: an account without a password (passkeys only) confirms
/// changes with a passkey instead.
/// </summary>
public sealed class SssklInfoResponse
{
    public required string Email { get; init; }
    public required bool IsEmailConfirmed { get; init; }
    public bool HasPassword { get; init; }
}

public sealed class SssklRefreshRequest
{
    public string? RefreshToken { get; init; }
}

public sealed class RegisterRequest
{
    /// <summary>
    /// The user's email address
    /// </summary>
    public required string Email { get; init; }
    
    /// <summary>
    /// The user's username.
    /// </summary>
    public required string UserName { get; init; }
    
    /// <summary>
    /// The user's name.
    /// </summary>
    public required string Name { get; init; }
    
    /// <summary>
    /// The user's user surname.
    /// </summary>
    public required string Surname { get; init; }

    /// <summary>
    /// The user's password.
    /// </summary>
    public required string Password { get; init; }

    /// <summary>Optional: the code of an invite link; a working one gives the account the User role straight away.</summary>
    public string? InviteCode { get; init; }
}

public sealed class LoginRequest
{
    /// <summary>
    /// The user's email address which acts as a user name.
    /// </summary>
    public required string UserName { get; init; }

    /// <summary>
    /// The user's password.
    /// </summary>
    public required string Password { get; init; }

    /// <summary>
    /// The optional two-factor authenticator code. This may be required for users who have enabled two-factor authentication.
    /// This is not required if a <see cref="TwoFactorRecoveryCode"/> is sent.
    /// </summary>
    public string? TwoFactorCode { get; init; }

    /// <summary>
    /// An optional two-factor recovery code from <see cref="TwoFactorResponse.RecoveryCodes"/>.
    /// This is required for users who have enabled two-factor authentication but lost access to their <see cref="TwoFactorCode"/>.
    /// </summary>
    public string? TwoFactorRecoveryCode { get; init; }
}

public sealed class PasskeyDto
{
    public required string CredentialIdBase64 { get; init; }
    public string? DisplayName { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

public sealed class DeletePasskeyRequest
{
    public required string CredentialIdBase64 { get; init; }
}

public sealed class CreatePasskeyRequest
{
    [JsonPropertyName("credential")]
    public required JsonElement Credential { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }
}


