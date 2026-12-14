# Changelog

## Unreleased

### Added

- New accounts wait for approval: a self-registered Guest only reaches its own account, settings and about until an admin gives it the User role (API: 403 `code: membership_pending`; SPA: a "wacht op goedkeuring" page; app: a notice on Kassa and Meer). Admins get a notification when a new registration confirms its email, and the admin users page tags and filters pending accounts with a "Goedkeuren" button.
- `Reviewer` role for app-store review accounts: sees what members see, can't order or change shared data (403 `code: reviewer_read_only`), can still manage and delete its own account.
- Deleting an account archives it: personal data is anonymised and sign-in data removed, but orders, top-ups and the saldo stay for the bookkeeping. Members can only delete their account with a saldo of € 0,00 (409 otherwise); admins can archive any account, which stays in the admin user list as "Gearchiveerd".
- Event images are re-encoded on upload: orientation applied, metadata (GPS) stripped, at most 2048 px, JPEG. HEIC/HEIF uploads are refused with a Dutch message.
- Per-user rate limits on writes (60 a minute, kiosks 300) and on the place search (30 a minute), configurable in the `RateLimiting` section.
- "Ontdek SSSKL": a page that shows what SSSKL can do, with the onboarding checklist, on the website and natively in the app. Members see it once by themselves (on the website and in the app together); it stays in the menu, and admins can show it to everyone again (Globale instellingen → Ontdek SSSKL).
- Data retention: every night the API deletes notifications older than 180 days, audit entries older than two years, app push tokens not registered again for 180 days, and accounts whose email address wasn't confirmed within 7 days and that have no orders or top-ups. The periods are global settings (Administratie → Globale instellingen → Bewaartermijnen, 0 keeps forever) and are listed on Instellingen → Persoonlijke gegevens. Orders, top-ups and corrections are never deleted. `Retention:Enabled=false` turns the cleanup off.
- Onboarding checklist for new members ("Aan de slag"): passkey, push notifications, profile picture and the calendar feed, on the POS page and on the app's Profiel tab. Steps tick themselves; closing it holds on every device (`GET /api/v1/applicationuser/me/onboarding`, `POST .../me/onboarding/dismiss`).
- "Overal uitloggen" (Instellingen → Accountbeveiliging): a new security stamp ends every session (refresh tokens at once, access tokens within the hour), forgets all push devices and emails a security alert (`POST /api/v1/applicationuser/me/sign-out-everywhere`).
- Device list on the same tab: the app installs and browsers that get your notifications, each removable (`GET`/`DELETE /api/v1/notifications/devices`).
- Admins need two-factor authentication or a passkey: until they set one up, admin endpoints answer 403 (`code: admin_second_factor_required`) and the SPA shows a banner with links to set it up. Member endpoints keep working. `Security:RequireAdminSecondFactor=false` turns it off.
- Security headers: a full Content-Security-Policy in report-only mode (reports go to Sentry) next to the enforced `frame-ancestors`/`object-src`/`base-uri`, and a Permissions-Policy, on Static Web Apps and in the Docker image. See `docs/security-headers.md`.
- Audit log for money and admin actions (top-ups, order deletes and corrections, users, products, settings, roles, notifications, achievement awards): who did it, when, and the values before and after. Admins read it at Administratie → Auditlog, filtered by kind, user and period (`GET /api/v1/audit`).
- Order corrections: members can no longer delete their own orders after a configurable window (`OrderSelfDeleteHours`, default 24 hours); after that they send a "Klopt niet" request that an admin approves (the order is refunded) or rejects, on the admin orders page and in the app.
- Credit limit: the `MinimumSaldo` global setting refuses orders (409) that would take a member below it; empty means no limit.
- `POST /api/v1/order` accepts an `Idempotency-Key` header; a retried request returns the first result instead of charging again. The SPA and the app send it.
- Security emails when a password, email address, 2FA setting, recovery codes or passkey changes.
- Mobile app (.NET MAUI, iOS and Android) in `Mobile/`: native POS, profile, and achievement and "what's new" popups; the rest of the SPA runs in a WebView that shares the app's session.
- Embedded mode in the SPA: inside the mobile app it skips its own popups, push prompt and service worker, and hands `/pos` and logout over to the app.

### Fixed

- Profile pictures kept the photo's EXIF metadata, including where it was taken, and they are public. Uploads now drop all metadata, and the nightly maintenance run re-encodes the older pictures once (new URLs, so caches don't serve the old files).
- The per-IP limits on sign-in and email endpoints could be skipped with a trailing slash (`/identity/login/`).
- `POST /api/v1/identity/manage/2fa` returned the authenticator's shared key to any session, also with 2FA on; it now only does while 2FA is off (setup), so a session alone can't make codes.
- Adding a passkey needs the owner to confirm first: `POST /api/v1/identity/PasskeyCreationOptions` with the `password`, plus a `twoFactorCode` or `passkeyCredential` when 2FA is on or the account has no password (400 `ReauthenticationRequired` otherwise; the GET only still works for an account with nothing to confirm with). An account without a password confirms a new email address with a passkey (`manage/info` takes `twoFactorCode`/`passkeyCredential` and returns `hasPassword`).
- The event place search (`GET /api/v1/events/places`) was open to anonymous callers and the event `.ics` download needed signing in (an `[AllowAnonymous]` sat on the wrong action).
- Split orders no longer lose items: the remainder is spread over the members instead of being rounded away.

## 3.11.0 - 2026-10-25

### Added

- Cloudflare Turnstile on login, register, forgot-password and resend-confirmation (configured and switched on in Global Settings).
- Per-IP rate limiting on login and email-sending identity endpoints.
- Global ProblemDetails exception handler with trace ids.
- Blob storage readiness check and `/healthz/live` liveness endpoint.
- Business metrics (orders, revenue, top-ups, push outcomes, side-effect failures, job durations) and background job spans.
- HSTS and basic security headers; Dependabot configuration.

### Fixed

- Saldo and stock updates are atomic, so concurrent orders for the same user or product no longer lose updates.
- Failures in live updates, achievements or notifications after an order is saved no longer return an error (which invited double charges on retry).
- Oversized images are rejected before decoding.
- Startup no longer runs migrations twice.

## `feature/achievement-rework` - 2026-09-19

### Added

- Introduced Achievement System 2.0 with tiered progression, achievement points, and expanded achievement metadata.
- Added user statistics tracking for product activity, orders, social actions, and top-ups through domain events.
- Added product-user statistic persistence and repository support.
- Added statistics recalculation jobs, including job status reporting and a recalculation timestamp for user stats.
- Added a frontend statistics view with user stat models, tier badges, and leaderboard/profile integration.
- Added administration controls for achievement management and user statistics/recalculation workflows.
- Added database migrations and indexes for achievements, user stats, product-user stats, and DTU query optimization.

### Changed

- Updated achievement, application-user, order, product, notification, quote, reaction, and top-up services to participate in the revised achievement and statistics flows.
- Extended achievement and application-user APIs with revised DTOs, listing data, and recalculation endpoints.
- Added shared domain-event dispatching and achievement event handling for consistent stat and achievement updates.
- Refined the Angular achievement detail, listing, modal, admin, leaderboard, and user-profile experiences.

### Tests

- Updated controller, repository, service, order, and achievement-rule tests for the revised behavior.
- Added coverage for the new achievement, user-stat, event-dispatching, and recalculation pathways.