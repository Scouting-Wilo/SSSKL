# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Overview

SSSKL is a POS / club management system for Scouting Wilo: a .NET 11 ASP.NET Core API in `Backend/` (onion architecture across `SSSKL.Domain`, `SSSKL.Contracts`, `SSSKL.Application`, `SSSKL.Infrastructure` and `SSSKL.Web`) plus an Angular 22 SPA (`Frontend/`) and a .NET MAUI mobile app (`Mobile/`, see below), orchestrated locally with .NET Aspire (`Backend/SSSKL.AppHost/`). Backend project paths below are relative to `Backend/` unless they start with `Backend/`. Docs live in `docs/` (Docker and releases in `docs/docker.md`). The backend solution `SSSKL.slnx` sits at the repo root (Mobile isn't in it), next to `Directory.Build.props`, `Directory.Packages.props` and `.config/`, which Backend and Mobile share. Package versions are centrally managed in `Directory.Packages.props` (add `<PackageReference>` without a version in csproj files); shared MSBuild properties (version, SixLabors license path) live in `Directory.Build.props`.

## Commands

### Backend (run from repo root)
```bash
dotnet run --project Backend/SSSKL.AppHost  # full stack: SQL Server, Azurite, API (:5251), frontend (:4200); needs the Aspire CLI
dotnet build SSSKL.slnx
dotnet test SSSKL.slnx
dotnet test Backend/SSSKL.Application.Test --filter "FullyQualifiedName~OrderServiceTests"          # one class
dotnet test Backend/SSSKL.Application.Test --filter "FullyQualifiedName~OrderServiceTests.CreateOrder" # one method/prefix
dotnet ef migrations add <Name> --project Backend/SSSKL.Infrastructure --startup-project Backend/SSSKL.Web --output-dir Persistence/Migrations
```
- The build needs a SixLabors ImageSharp license at the **repo root** as `sixlabors.lic` (see `docs/SIXLABORS_LICENSE_SETUP.md`).
- The AppHost (Aspire 17) is a plain `Microsoft.NET.Sdk` project with `Aspire.Hosting.AppHost`: the API is added with `AddDotnetProject` (a path, no `ProjectReference`) and the SPA with `AddJavaScriptApp(..., "start")`, which also runs `npm install`. The dashboard and orchestrator come from the Aspire CLI (`dotnet tool install -g Aspire.Cli`), so `dotnet run` fails without it.
- Scalar API docs: `http://localhost:5251/scalar` (Development only).
- MediatR (v13+) is commercially licensed; the Community license key is read from `MediatR:LicenseKey` (user-secrets locally, App Service setting `MediatR__LicenseKey` in production; see `docs/MEDIATR_LICENSE_SETUP.md`). Without it MediatR only logs a warning, so tests and CI don't need it.
- Migrations are applied automatically on startup (`db.Database.MigrateAsync()` in `SSSKL.Web/Program.cs`) and live in `SSSKL.Infrastructure/Persistence/Migrations/`. The `dotnet-ef` tool is pinned in `.config/dotnet-tools.json` (`dotnet tool restore`).

### Frontend (run from `Frontend/`)
```bash
npm start                  # runs setup-ssl.js then ng serve on $PORT (Aspire sets PORT=4200)
npm run build              # output: dist/SSSKL/browser
npm test                   # Vitest via @angular/build:unit-test, single run
npm run test:coverage
npm run test:update        # update snapshots
npx ng test --no-watch --include src/app/features/orders/services/order.service.spec.ts   # single spec
npm run e2e:install        # once: Playwright Chromium
npm run e2e                # Playwright; starts the API (E2E env, :5252) and ng serve (:4300), or reuses running ones
npx playwright test e2e/pos-order.e2e.ts   # single e2e spec
```
- E2E specs live in `Frontend/e2e/*.e2e.ts` (outside `src/`, so Vitest skips them; Sonar ignores `sonar.sources` and needs the `e2e/**` entry in `sonar.exclusions`). `auth.setup.ts` stores a logged-in state per role in `e2e/.auth/`; seeded users are mirrored in `e2e/support/users.ts`. Specs run serially against one database and must tolerate data left by earlier runs when servers are reused (assert deltas, use unique names).
- `npm start` and `npm run build` go through `ng-env.js`, which injects `PRIMEUI_LICENSE_KEY` (from the environment or gitignored `Frontend/.env`, see `.env.example`) as a build-time define. The Static Web Apps deploy reads it from the `PRIMEUI_LICENSE_KEY` repo secret; without it the app builds but PrimeUI shows a license banner.

## Backend architecture

Onion architecture; project references only point inwards, so the compiler enforces the layering:

```
SSSKL.Domain ← SSSKL.Contracts ← SSSKL.Application ← SSSKL.Web
                     ↑                                    │
             SSSKL.Infrastructure ←───────────────────────┘
```

- **`SSSKL.Domain`**: entities (`Entities/`), domain events (`Events/`: `OrderPlacedEvent`, `TopUpEvent`, `QuoteCreatedEvent`, `QuoteVotedEvent`, `ReactionAddedEvent`), constants (`Constants/Roles.cs`: Admin, Kiosk, User, Guest; `GlobalSettingsKeys`) and `Exceptions/` (`NotFoundException`, `ConflictException`). Domain events implement `IDomainEvent : MediatR.INotification`. Only depends on `Microsoft.Extensions.Identity.Stores` (for `IdentityUser`/`IdentityRole`) and `MediatR.Contracts`; no EF Core or ASP.NET Core. Put EF mapping in `ApplicationDbContext.OnModelCreating`, not as EF attributes on entities.
- **`SSSKL.Contracts`**: DTOs (`Dto/`, `Dto/Api/v1/`, paged lists return `PaginationObject<T>` with `skip`/`take`), and the interfaces of repositories (`Repositories/`), ports implemented in Infrastructure/Web (`Services/`: `IPurchaseNotifier`, `IEventNotifier`, `IWebPushService`, `ITurnstileService`), agents (`Agents/IBlobStorageAgent`) and `Events/IDomainEventDispatcher`. `Telemetry/SssklTelemetry` holds business metrics.
- **`SSSKL.Application`**: CQRS with MediatR. Each use case is a command or query record plus an `internal sealed` handler in `Features/<Feature>/Commands|Queries/<UseCase>/` (one file each), with entity-to-DTO mappings in `Features/<Feature>/<Feature>Mappings.cs`. Queries return DTOs and don't change state. Handlers use repository interfaces and never call `ISender`; logic shared between handlers lives in `Shared/` (`IUserNotifier`, `IAchievementAwarder`, `IUserRoleProvider`) or a feature-level helper (e.g. `QuoteAccess`, `EventAccess`). Handlers signal failures with `NotFoundException` (404), `UnauthorizedAccessException` (403), `ArgumentException` (400) and `ConflictException` (409), which `GlobalExceptionHandler` maps. `EventHandlers/AchievementEventHandler` handles every domain event (`INotificationHandler<T>`) to update `UserStat`/`ProductUserStat` and award achievements; `Events/DomainEventDispatcher` publishes in a new scope and `Events/ResilientNotificationPublisher` logs and swallows handler failures. `Behaviors/LoggingBehavior` logs every request. Also FluentValidation validators (`Validators/`) and `Util/`. Must not reference EF Core or ASP.NET Core. Handlers and notification handlers are registered by assembly scan in `DependencyInjection.cs` (`AddApplication`); register new shared services there.
- **`SSSKL.Infrastructure`**: `Persistence/ApplicationDbContext`, migrations, repositories (`Persistence/Repositories/`), `Agents/BlobStorageAgent`, and external services (`SmtpEmailSender`, `WebPushService`, `TurnstileService`). `DependencyInjection.cs` (`AddInfrastructure` on `IHostApplicationBuilder`) registers SQL Server, blob storage, repositories and these services. Most repositories use `IDbContextFactory<ApplicationDbContext>` (a context per operation); `QuoteRepository`, `ReactionRepository`, `NotificationRepository`, `PushSubscriptionRepository`, `RoleRepository`, `GlobalSettingRepository`, `UserImageRepository` and `BlobStorageItemRepository` use the scoped context so tracked entities (roles, the Identity user) share a unit of work. Repositories throw `NotFoundException`, which `GlobalExceptionHandler` translates to 404. Global settings are read from the singleton `Services/GlobalSettingsCache` (`IGlobalSettingsCache`: the whole table loaded in one query, case-insensitive keys, kept for `GlobalSettings:CacheDuration`, default 1 minute); `GlobalSettingRepository.GetByKey` reads it and `Upsert` clears it, so read settings through the repository or the cache, never straight from the `DbContext` (invalidation is per instance, so other App Service instances pick up a change when their cache expires). Code that writes settings past the repository (tests) must call `Invalidate()`.
- **`SSSKL.Web`**: composition root. `Program.cs`, controllers (`Controllers/v1/`, `[Route("v1/[controller]")]`, mounted under a `/api` group so real routes are `/api/v1/...`) that read claims, parse input and send requests through `ISender`, Identity endpoints incl. passkeys at `/api/v1/identity` (`Registrations/IdentityApiEndpointRouteBuilderExtensions.cs`), and the SignalR hub `Hubs/LiveMetricsHub` at `/hubs/livemetrics`, fed by singleton `Services/PurchaseNotifier`/`EventNotifier`. Production uses Azure SignalR unless `Azure:SignalR:Enabled` is false (the Docker image), then the API serves the hub itself.
- **Admin second factor** (`Registrations/AdminSecondFactor`): a global MVC filter refuses endpoints whose `[Authorize(Roles=...)]` lists Admin but not User to admins without 2FA or a passkey (403, ProblemDetails `code: admin_second_factor_required`); `GET applicationuser/me` returns `secondFactorRequired`, which drives the SPA banner and `role.guard`. Identity endpoints stay open so they can set it up. `Security:RequireAdminSecondFactor` (default on, off in the test environments).
- **API versioning**: released mobile apps keep calling the API, so the API stays backwards compatible with them. Never change or remove what an existing endpoint accepts or returns (routes, DTO fields, status codes); add optional fields or new endpoints instead. A breaking change goes in a new controller under a new version folder (`Controllers/v2/`, `[Route("v2/[controller]")]`, DTOs in `Dto/Api/v2/`), and the old version keeps working. Bump the version sparingly: if the latest version has no controller for that resource yet, add the new controller to that latest version instead of starting another one.
- **Background jobs**: `Features/Users/Stats/StatsRecalculationJob` and `Features/Orders/Export/OrderCsvExportJob` are singletons that track jobs in memory and run work on background threads using `IServiceScopeFactory` (one active job at a time; frontend polls status). Controllers reach them through start/status commands and queries.
- **Auth**: ASP.NET Core Identity with a `BearerOrCookie` policy scheme (Bearer header → bearer token, otherwise Identity cookie). Roles are seeded on startup. Antiforgery: a middleware issues a readable `XSRF-TOKEN` cookie; clients send `X-XSRF-TOKEN`.
- **Environments**: the test environments `IntegrationTest` and `E2E` (`SSSKL.Infrastructure/Hosting/TestEnvironments`, `IsTestLike()`) are treated like Development for cookie security, run on SQLite from `ConnectionStrings:db` (`SqliteFunctionsInterceptor` adds `GETDATE`/`GETUTCDATE`) and use `EnsureCreated` instead of migrations. `E2E` also deletes and recreates its database on startup, seeds fixed users/products/an event (`Registrations/E2ESeeder`, password from `E2E:UserPassword`, which `playwright.config.ts` sets as `E2E__UserPassword` from `e2e/support/users.ts`; set it yourself when you start the `e2e` profile by hand), stores blobs on disk (`LocalFileBlobStorageAgent`, `Storage:LocalRoot`) and refuses to start on App Service (`E2EGuard`); config is `appsettings.E2E.json` (never published), launch profile `e2e` on http://localhost:5252. Rate limits for the identity endpoints come from the `RateLimiting` section. `Storage:Provider` (`Infrastructure/Agents/BlobStorageProvider`) picks the blob store: `Azure` (the default; E2E defaults to `LocalFile`) or `LocalFile` (files under `Storage:LocalRoot`, used by the Docker image). Azure Blob Storage is configured from Aspire's `blobs` connection string, `Storage:ConnectionString`, or `Storage:ServiceUri` (managed identity), in that order.
- **Push notifications** (`docs/push-notifications.md`): `Shared/UserNotifier` stores the in-app notification and, with `sendPush`, sends web push (`WebPushService`) and app push (`Services/Push/NativePushService`: `FcmPushSender` via the Firebase Admin SDK, `ApnsPushSender` over HTTP/2; each skipped while its `Push:*` credentials are missing). Pass a `NotificationType`: users turn push off per type (`NotificationPreference`), `General` always pushes. `Shared/PushWarnings` sends the low-saldo/low-stock pushes after an order (thresholds `LowBalanceThreshold`/`LowStockThreshold` global settings); `Web/Services/ScheduledNotificationsService` (off in test environments and with `Notifications:Scheduler:Enabled=false`) sends `SendScheduledNotificationsCommand` every 10 minutes for event reminders and the weekly saldo reminder (below the `SaldoReminderThreshold` global setting, default 0).
- **Place search** (`GET /api/v1/Events/places?query=`, members and admins): the event forms' location search (SPA `shared/components/location-selector`, app `EventEditViewModel`). `Infrastructure/Services/GooglePlaceSearch` calls Google Places API (New) Text Search, biased to the Netherlands and cached a day, with the site's own Maps key (Global Setting `GoogleMapsApiKey`, sent with the site as Referer because that key is referrer-restricted) or, when set, a separate server key `Places:GoogleApiKey`; without a key it finds nothing and the forms take a typed name.
- **Site search** (`GET /api/v1/search?q=&take=`, members and admins, not kiosk or guest accounts): `Features/Search/Queries/Search` returns grouped `SearchResultsDto` (members like the users overview, without saldo; events and quotes the user may see, through `EventAccess.GetUserAccess` and `QuoteAccess.UserHasAccess` plus the role filters in the repositories' `Search` methods; products, only what the POS offers for non-admins). Case-insensitive contains (`ToLower().Contains`, works on SQL Server and SQLite), at least 2 characters (shorter gives empty groups), at most `take` (1-10, default 5) per group, events upcoming first. The SPA's header search (`layout/site-search`) and the app's Meer tab search bar (`SiteSearchViewModel`) also match the menu's pages themselves.
- **Link previews** (Open Graph, for WhatsApp and the like): crawlers don't run the SPA, so `Frontend/src/index.html` carries the default tags and image (`Frontend/public/og/ssskl.jpg`, 1200x630, rendered from `docs/branding/og-image.html` by `render.mjs`). Events have their own: the SPA and the app share `/api/share/events/{id}` (`Web/Controllers/ShareController`, not versioned), which gives crawlers (`Web/Services/LinkPreviewCrawlers`) the event's tags (`Features/Events/Share/EventSharePage`: title, Dutch date, place, the event image's 1200x630 `social-preview.jpg` or the default) and redirects people to `/events/{id}`; the app opens these links itself (`AppLinks.SharedEventPrefix`). Static Web Apps can't route `/events/*` to the API, so a link copied from the address bar only gets the default preview there; the Docker image's Caddy sends crawlers on `/events/{id}` to the share page.
- **Order rules** (`Features/Orders/OrderSettings`, `OrderUndo`): the `MinimumSaldo` global setting is enforced atomically in `OrderRepository.CreateRange` (409 with the message as ProblemDetails `detail`); members delete their own orders only within `OrderSelfDeleteHours` (default 24), after that they request an `OrderCorrection` that an admin approves (deletes and refunds the order) or rejects. `POST /api/v1/order` takes an optional `Idempotency-Key` header, stored as `OrderRequestKey` (`<user>:<key>`, request hash, the first result) for 2 days.
- **Audit log**: handlers of money and admin actions call `Shared/IAuditLog.RecordAsync` (best effort) with an action from `Domain/Constants/AuditActions` (`<Category>.<Verb>`; the category is the admin page's filter, so add new categories to `AuditActions.Categories` and the SPA's `AUDIT_CATEGORIES`). The actor comes from `ICurrentActor` (`Web/Services/HttpCurrentActor`). Updates record only changed values (`AuditDiff.Changes`); never record passwords or sensitive setting values. `AuditEntry` has no foreign keys and copies names.
- **Telemetry**: `SssklTelemetry.Name` (`"SSSKL"`) must match `BusinessTelemetryName` in `SSSKL.ServiceDefaults/Extensions.cs`, which subscribes to it. KQL queries for Application Insights are in `docs/APPLICATION_INSIGHTS_QUERIES.md` and the Azure Monitor workbook (dashboard) in `infra/monitoring/` (`ssskl-workbook.json`, deployed with `main.bicep`, see `docs/azure-monitor-dashboard.md`); update both when you add metrics or log messages.

## Backend tests

MSTest + FluentAssertions + NSubstitute + Bogus, one test project per layer:
- **`SSSKL.Application.Test`**: handler tests (`Features/<Feature>/`), shared-service, event handler, validator and util tests; dependencies mocked with NSubstitute, no database. Handlers are internal (`InternalsVisibleTo`); use `NullLogger<T>.Instance` for their loggers, because NSubstitute can't proxy `ILogger<T>` of an internal type.
- **`SSSKL.Infrastructure.Test`**: repository tests inherit `Util/RepositoryTest` (in-memory SQLite, `InitializeDatabase()`/`CleanupDatabase()`, seeded `TestUser`/`TestProduct`) and use `Util/MockDbContextFactory`; also agent, web push and Turnstile tests, plus handler tests (`Features/`: reactions, notifications, roles, settings, blobs) that run against real repositories.
- **`SSSKL.Web.Test`**: controller tests that mock `ISender`, and integration tests (`Integration/`) that send real HTTP requests through `Integration/Infrastructure/SssklWebApplicationFactory` (IntegrationTest environment, one temp SQLite file per factory, fakes for email/web push/blob storage exposed as `Emails`/`Push`/`Blobs`; `WithSetting`/`WithServices` for overrides). Test classes derive from `IntegrationTestBase`, own one static factory (`[ClassInitialize]`/`[ClassCleanup]`) and use its helpers (`CreateAuthenticatedClientAsync(role)`, `SeedProductAsync`, `WithDbAsync`, `PollAsync`). Classes run in parallel (`MSTestSettings.cs`), so give each test its own users and data.
- CI (`.github/workflows/dotnet.yml`) excludes Migrations, Controllers, `Program.cs` and `DependencyInjection.cs` from Sonar coverage.
- CI only runs what a push or PR changes: each workflow (`dotnet.yml`, `frontend-ci.yml`, `mobile.yml`) first calls `changes.yml`, which outputs `backend`/`frontend`/`mobile` from path patterns, and its jobs skip otherwise (a skipped job still satisfies the required `Build & Test` check; trigger `paths:` filters would leave it pending). Backend changes also run the frontend's E2E suite. Release tags and manual runs build everything. Update the patterns in `changes.yml` when an area starts reading new files.
- CodeQL (`.github/workflows/codeql.yml`, advanced setup, `security-and-quality` queries) scans C# (Backend and Mobile, `build-mode: none`, so no SixLabors license or MAUI workload), TypeScript and the workflows on every PR and master push and weekly. Keep CodeQL's default setup off in the repository settings.

## Frontend architecture (`Frontend/src/app/`)

- `core/`: auth (`auth.service`, `auth.interceptor`, guards incl. `role.guard`), `api-base.interceptor` (prefixes `/api/` and `/hubs/` requests with `environment.apiUrl`, which is injected at build time via `CUSTOM_API_URL`), shared models, and app-wide services.
- `features/<feature>/`: lazy-loaded feature areas, each with its own components and a `services/` folder for its HTTP service.
- `layout/` (shell, header, sidebar) and `shared/` (components, directives, pipes, utils).
- UI uses PrimeNG + Tailwind (`tailwindcss-primeui`). UI strings are Dutch, provided by `core/services/language.service.ts` (`translate(key)`); add new keys there.
- PWA with service worker (`ngsw-config.json`) and web push notifications.
- Passkey login (`features/auth/login.component.ts`, `services/webauthn.service.ts`) works without a user name (discoverable passkeys). The login page also keeps a conditional (`mediation: 'conditional'`) passkey request pending, so the browser offers passkeys in the user name field's autofill; only one passkey request can be pending, so it is aborted before the passkey button or a password login runs and restarted after they fail. Off in embedded mode.
- Security headers (CSP, report-only for now, and Permissions-Policy) are set in both `src/staticwebapp.config.json` and `Frontend/Caddyfile`; keep them the same and read `docs/security-headers.md` before adding a third-party script, frame or API host. The production build must not emit inline scripts (critical CSS inlining is off).
- Site search (`layout/site-search`): a header button and Ctrl/Cmd+K open a PrimeNG dialog (combobox + listbox, arrow keys, Enter, Escape) that asks `GET /api/v1/search` 250 ms after the last keystroke and matches the sidebar's pages itself; the sidebar menu is built by `layout/sidebar/menu-items.ts` (`buildMenuItems`), which both use. Members open the profile drawer, events/quotes their page, products `/admin/products` for admins and `/pos` otherwise. Only for members and admins; not in embedded mode (no header there).
- Kiosk accounts on the POS (`features/pos`): after `KIOSK_RESET_MS` (60 s) without a touch the selection clears for the next person, after `KIOSK_SCREENSAVER_MS` (2 min) the POS opens `/leaderboard/livedisplay?kiosk=1` as a screensaver (a tap or key goes back to `/pos`). `core/services/wake-lock.service` keeps the screen on there and on every live display. Not in embedded mode.
- The logged-out home page shows one store badge for the device (`shared/components/store-badge`: App Store on iOS/iPadOS, Google Play on Android, none on desktop or in the app); store IDs live in `core/config/app-stores.ts`. Safari's smart app banner is the `apple-itunes-app` meta tag in `src/index.html`.

Follow `Frontend/AGENTS.md` for Angular code. Key rules: standalone components (don't set `standalone: true`), `ChangeDetectionStrategy.OnPush`, signals + `computed()` for state, `input()`/`output()` functions, `inject()` instead of constructor injection, native control flow (`@if`/`@for`), `class`/`style` bindings instead of `ngClass`/`ngStyle`, `host` object instead of `@HostBinding`/`@HostListener`, reactive forms, and WCAG AA / AXE compliance.

## Mobile app (`Mobile/`)

.NET MAUI app for iOS and Android. It talks to the same API.

It is not in `SSSKL.slnx` (backend CI, its Sonar project and the App Service deploy don't build it) and has its own solution `Mobile/SSSKL.Mobile.slnx`, CI (`mobile.yml`) and SonarCloud project. Build the MAUI app explicitly with `-f net11.0-android|net11.0-ios`.

**Projects**
Onion architecture like the backend; project references only point inwards, so the compiler enforces the layering:

```
SSSKL.Mobile.Domain ← SSSKL.Mobile.Core ← SSSKL.Mobile.Infrastructure ─┐
                              ↑                                            ├─ SSSKL.Mobile (MAUI, composition root)
                              └──────────── SSSKL.Mobile.Presentation ─────┘
```

- **`SSSKL.Mobile.Domain`** (net11.0, no dependencies): client-side copies of the API DTOs (`Models/`; SSSKL.Contracts isn't referenced, it pulls in Identity and MediatR), the token pair (`Auth/TokenSet`) and pure logic (`Chooser/FingerChooser`).
- **`SSSKL.Mobile.Core`** (the application layer; not named "Application", which would hide MAUI's `Application` class in the `SSSKL.Mobile` namespace): ports implemented by Infrastructure or the MAUI app (`Api/ISssklApi` + `ApiException`, `Auth/ITokenStore`/`ITokenRefresher`/`IPasskeyApi`/`IPasskeyAuthenticator`, `Services/Abstractions`: `IAppNavigator`, `IUserDialogs`, `IHaptics`, `ISettingsStore`, ...), `Configuration/AppEndpoints`, `Navigation/NativeRoutes`, popup coordinators (`Popups/`), `CurrentUserService`, `ThemePreference` and:
  - **`Auth/AuthSession`** holds the bearer tokens and refreshes them, one refresh at a time. Sign-in and sign-out bump a session generation; a refresh that finishes after the session changed is discarded (no store write, no `TokensChanged`).
  - **`Auth/PasskeySignIn`**: native passkey sign-in (see Login).
- **`SSSKL.Mobile.Infrastructure`**: the API adapters: `Api/SssklApiClient`, `Auth/IdentityTokenRefresher`, `Auth/PasskeyApi`, `Auth/PasskeyJson` (WebAuthn JSON for the iOS passkey API), the wire-only DTOs and `Serialization/ApiJsonContext`.
  - **`Auth/AuthTokenHandler`** adds the bearer header and retries once after a refresh on a 401.
- **`SSSKL.Mobile.Presentation`** (no MAUI, never references Infrastructure): view models (CommunityToolkit.Mvvm), Dutch strings and icon names (`Localization/Texts`, `Icons`), the "Meer" menu (`Navigation/MoreMenu`), the tab badge state (`Services/NotificationInbox`) and the WebView rules (`Web/`, with its own `WebJsonContext`).
- Each layer registers itself in its `DependencyInjection.cs` (`AddCore`, `AddInfrastructure`, `AddPresentation`); `MauiProgram` calls them and adds the platform adapters for the ports and the pages.
- **`SSSKL.Mobile`** (net11.0-android/net11.0-ios): XAML pages, Shell and the platform code (`Platforms/*/WebViewPlatform.*.cs`): the composition root.
- **`SSSKL.Mobile.Test`**: MSTest tests for the four layer projects, in a folder per layer (`Domain/`, `Core/`, `Infrastructure/`, `Presentation/`).

**Native vs. web**
- Native screens: the welcome page (signed out), the tabs Kassa (POS), Notificaties (tab badge = unread count, `Services/NotificationInbox`) and Profiel, and pushed pages: settings, Mijn bestellingen, Mijn saldo, Saldolijst, Leaderboard, Statistieken, Achievements (+ detail), other members' profiles (`users/{id}`, the app's own route), Over SSSKL, Evenementen (+ detail: RSVP, image, delete) and Quotes (+ detail: vote, delete), both with comments (`Controls/CommentsView`), and Vingeren (`chooser`, app only, like Chwazi: everyone puts a finger down and it picks winners or teams; logic in Domain's `Chooser/FingerChooser`, fingers from `Controls/MultiTouchView`, a `GraphicsView` with per-platform multi-touch in `Platforms/*/MultiTouchPlatform.*.cs`); plus the achievement and "what's new" popups.
- The "Meer" tab starts with a search bar (Presentation's `ViewModels/SiteSearchViewModel`, `MoreViewModel.Search`): menu entries match at once, the API's site search after 250 ms; while something is typed the grouped results replace the menu, and a hit opens its SPA-style path (`users/{id}`, `events/{id}`, `quotes/{id}`, `pos` or `admin/products`) through `IAppNavigator.OpenAsync`.
- The "Meer" tab lists the features without a tab; the login sheet, admin pages and the quote form (`quotes?new`, `quotes?edit=<id>`) show the SPA in a WebView.
- The event form (`events/new`, `events/{id}/edit`) is native (`Views/EventEditPage`, `EventEditViewModel`): the description is plain text (`DescriptionText`, formatting from the website is kept while unchanged), the location comes from the API's place search, and it posts the same multipart form as the SPA (Infrastructure's `Api/EventForm`).
- `Navigation/NativeRoutes` decides which SPA routes open natively (menu entries, notification `LinkUri`s, `?userId=` for stats/achievements); `IAppNavigator.OpenAsync(path)` goes through it, pushes the page on the current tab (`Views/INativePage.Prepare` gets the route) and falls back to the WebView.
- Push: Core's `Push/PushRegistration` registers the device token (`IPushPlatform`, implemented by `Services/PushPlatform` + `Platforms/*/PushPlatform.*.cs`) after sign-in and on every start, and unregisters it before sign-out; `Push/PushEvents` carries taps (opened via `IAppNavigator.OpenAsync`) and foreground pushes (badge refresh). Android uses FCM (`Xamarin.Firebase.Messaging`) and only has push when `Platforms/Android/google-services.json` exists (gitignored; CI writes it from the `GOOGLE_SERVICES_JSON` secret). iOS uses APNs: device builds carry `aps-environment` (`Platforms/iOS/Device.entitlements` for Release, production gateway; `DeviceDevelopment.entitlements` otherwise), so the App ID needs the Push Notifications capability; simulator builds have no push. The app asks for notification permission when the tabs first show (`PushRegistration.RegisterAsync`, even without a token); the settings page shows the permission (`PushPermission`) with a button that asks or opens the phone's notification settings, and has a switch per notification type.
- Universal links (iOS `applinks:`) and Android App Links open links to the site's native pages in the app: Core's `Navigation/AppLinks` (`HandledPrefixes`, kept in step with the `applinks` components in `Frontend/public/.well-known/apple-app-site-association` and `MainActivity`'s `IntentFilter`; a test checks both) keeps the link until the shell is shown (after start-up or sign-in), then `AppNavigator.OpenAppLink` opens it. `Services/AppLinkReceiver` gets the links from MauiProgram's lifecycle events (Android `OnCreate`/`OnNewIntent`, iOS `SceneWillConnect`/`SceneContinueUserActivity`). `/api/`, `/hubs/` and `/.well-known/` URLs never open in the app.
- Tapping the open tab again pops it to its root page (`Controls/TabReselect`, hooked in by the platform `SssklShellRenderer`s); switching tabs keeps each tab's stack.
- Kassa (`PosPage`) uses the whole width (no `ReadableWidth`) and picks a layout from Presentation's `Layout/PosLayout`: Compact (phone), Split (products and people side by side) or Wide (the pay panel in a right-hand column); tiles per row follow the column width. On a kiosk account it clears the selection after 60 s without a touch and opens `Views/ScreensaverPage` (the SPA's live display full screen, a tap closes it) after 2 minutes, through `IAppNavigator.ShowScreensaverAsync`; the screen stays on while Kassa shows (`PosViewModel.Activate`/`Deactivate`/`NoteActivity`).
- Paged lists derive from `ViewModels/PagedListViewModel`; dates and money go through `ViewModels/Display` (Dutch, UTC shown in local time).
- Shared page states: `Controls/SkeletonView` while a first load runs (`ShowSkeleton`), `Controls/ErrorStateView` when it failed (`HasLoadError`, retry runs the load command; a failed refresh only toasts, see `ViewModels/LoadFailure`) and `Controls/EmptyStateView` in every `CollectionView.EmptyView`. Option switches use `Controls/SegmentedControl` (`SelectedValue` from the view model, a tap runs `Command` with the segment's value).
- List rows animate with `Controls/ListAnimation` (`ListAnimation.Rows="True"` on the `CollectionView`, `ListAnimation.Row="True"` on its item template's root): only rows just added fade in, never recycled cells (rules in Presentation's `Motion/ListMotion`); a paged list animates a row out through `PagedListViewModel.BeforeRemove` + `RemoveItemAsync`. Off with the system's reduce-motion setting (`Controls/ReducedMotion`).
- Native pages keep their content at most 640 wide and centred on wide screens (`Controls/ReadableWidth`, set by the implicit `ContentPage` style); full-screen pages (WebView, login sheet, chooser, popups) set `ReadableWidth.Maximum` to 0.
- Store screenshots (Android and the iPhone simulator, Maestro) and the Play graphics: see "Store screenshots and graphics" in `docs/mobile-release.md`.
- Event maps: the event page shows the location on a still map (`Controls/PlaceMapView`, Microsoft.Maui.Controls.Maps: MapKit on iOS, Google Maps SDK on Android) with "Bekijk op kaart" and "Route plannen" in the phone's maps app (Core's `IMapsApp`, `Services/MapsApp`, falling back to Google Maps in the browser). Android only shows the map in builds with `-p:SssklGoogleMapsAndroidKey` (manifest placeholder + assembly metadata; release CI passes the `GOOGLE_MAPS_ANDROID_API_KEY` secret), because the SDK crashes without a key; the view model only sets `Place` when `IMapsApp.CanShowMap`.
- Remote images fade in with `Controls/FadeImage`. The selected tab shows a filled icon (`tab_*_selected.svg`), swapped in `AppShell.UpdateTabIcons`. On iOS only the tab roots use large titles (`ios:Page.LargeTitleDisplay`; the implicit page style sets Never).
- Font sizes come from the type scale in `Resources/Styles/Styles.xaml` (`FontSize*` resources; `Controls/TypeScale` in code), not literal numbers. Haptics go through Core's `IHaptics`.
- Bind commands of toolkit behaviors (`TouchBehavior`) from code, or use `Controls/Pressable`: behaviors don't inherit the page's `BindingContext`.
- Icons are Tabler Icons (MIT) SVGs in `SSSKL.Mobile/Resources/Images` (`ti_*.svg`, tab bar `tab_*.svg`), listed in `Presentation/Localization/Icons` and shown with `Controls/IconView` (tinted at runtime). Copy new ones from the `@tabler/icons` npm package's `icons/outline/` with `stroke` set to `#000000` and the full MIT notice in a comment at the top; a test checks every icon file for it.

**Login**
- Signed out (also after sign-out, session expiry and the SPA's `ssskl-app://logout`), the window root is the native `Views/WelcomePage` (logo, version, "Inloggen met passkey", "Inloggen"). It sits on the splash's brand colour (`Brand`) in both colour modes; `Services/BrandSystemBars` gives the system bars light icons while it shows.
- "Inloggen" opens `Views/LoginPage` as a modal sheet (page sheet on iOS, swipe-down closes it; close button and Android back close it too). A new `LoginPage` is resolved per tap.
- The sheet uses the SPA's own `/login` page, so Turnstile, 2FA and passkeys keep working. When it has the tokens it dismisses itself and `AppNavigator.CompleteSignInAsync` switches the root to the `AppShell`.
- After login the app reads `access_token`/`refresh_token` from the WebView's storage and keeps them in SecureStorage.
- The app then injects them into every SPA page with a document-start script (`Web/WebSessionScript`). That script also sets `window.SSSKL_APP`.
- "Inloggen met passkey" signs in natively through the API, without the WebView: Core's `Auth/PasskeySignIn` gets (through Infrastructure's `PasskeyApi`) `GET identity/PasskeyRequestOptions` without a user name (any discoverable passkey), shows the system passkey sheet (`Services/PasskeyAuthenticator`: AuthenticationServices on iOS 16+, AndroidX Credential Manager on Android 9+) and posts the assertion to `identity/PasskeyAssertion` for bearer tokens. Both calls share a fresh cookie container (the API keeps the challenge in a cookie). The API accepts the app's WebAuthn origins via `PasskeyOriginPolicy` (`https://<WEBSITE_DOMAIN>` plus `Passkeys:AllowedOrigins`, the Android `android:apk-key-hash:` of each signing key in `assetlinks.json`). The site vouches for the app in `Frontend/public/.well-known/` (`assetlinks.json` with `get_login_creds`, `apple-app-site-association` with `webcredentials`); iOS device builds carry `webcredentials:ssskl.scoutingwilo.nl` (`Platforms/iOS/Device.entitlements`, not on simulator builds).

**SPA embedded mode** (`core/services/embedded.service.ts`)
- Detected by `window.SSSKL_APP` or the `SSSKLApp/` user-agent token.
- In embedded mode the SPA skips its achievement and what's-new modals, the push prompt and the service worker.
- It hands `/pos` (`core/auth/native-route.guard.ts`) and logout over to the app by navigating to `ssskl-app://<action>`. `Web/WebNavigationPolicy` intercepts these navigations.
- `nativePageGuard` (same file) hands routes the app has natively back with `ssskl-app://open?path=<url>` when the user navigates to them inside the SPA (e.g. to the event a form just saved; `event-edit` goes to the saved event in embedded mode). Pages the app opened itself (the initial URL, or `window.ssskl.navigate`, whose navigations carry the `FROM_APP_STATE` state) render. The app then closes its WebView page and shows the native page (`AppNavigator.OpenFromWebAsync`). Keep the guarded routes in step with `Navigation/NativeRoutes`.
- `quotes?new` / `?edit=<id>` open the quote form dialog; in embedded mode the quotes page hands the result back (`/quotes/<id>`) and resets its URL so the reused WebView can open the form again.
- The SPA only hands logout to the app when the user signs out or the refresh token is rejected (400/401). Other refresh failures (offline, 5xx) don't sign out in embedded mode (`auth.interceptor.ts`).
- `GET achievement/entries/unseen` marks the entries as seen. Only the app's `AchievementPopupCoordinator` may call it in embedded mode.

**Commands**

```bash
dotnet test Mobile/SSSKL.Mobile.Test                                  # no workload needed
sudo dotnet workload install maui-android maui-ios                    # once, for the app itself
cd Frontend && npm run start:mobile                                   # SPA on http://0.0.0.0:4300, proxies /api to $SSSKL_API_URL (default http://localhost:5251)
dotnet build Mobile/SSSKL.Mobile -t:Run -f net11.0-android            # Debug: http://10.0.2.2:4300
dotnet build Mobile/SSSKL.Mobile -t:Run -f net11.0-ios                # Debug: http://localhost:4300
dotnet build Mobile/SSSKL.Mobile -c Release -p:SssklWebUrl=https://... # override URL; API defaults to the SPA origin (-p:SssklApiUrl=...)
```

Release builds default to `https://ssskl.scoutingwilo.nl`.

**Native AOT**
- Release publishes use Native AOT (`PublishAot`); Debug builds don't.
- On iOS it only applies to device publishes (`-r ios-arm64`), not simulator builds. On Android the SDK still marks it experimental (warning XA1040).
- Keep the code reflection-free:
  - compiled bindings with `x:DataType`
  - JSON only through source-generated contexts: `ApiJsonContext` in Infrastructure (add new DTO types there) and Presentation's `WebJsonContext`
- The layer projects have `IsAotCompatible` set, so the analyzers flag reflection use.
- The only expected trim warning is IL2104 from CommunityToolkit.Maui. CI is `.github/workflows/mobile.yml`: the layer tests, a Release Android build, an unsigned iOS simulator build, and the SonarCloud analysis (`scouting-wilo_SSSKL_Mobile`, on the `xcode-27` runner because only macOS builds both platforms; coverage counts Core only, via `Mobile/coverage.runsettings`).

**Store releases**
- `.github/workflows/mobile-release.yml` runs on the same `vX.Y.Z` tag as the API. It builds and signs each app once, then moves that build through approval-gated environments: TestFlight → App Store and Play internal testing → production. Pre-release tags stop after testing.
- Only after the Play production deployment is approved and succeeds, `android-github` attaches the signed universal `.apk` to the tag's GitHub release (`SSSKL-X.Y.Z.apk`) for Obtainium. Pre-release tags and a rejected production deployment publish no `.apk`.
- The uploads use fastlane (`Mobile/Gemfile`, `Mobile/fastlane/Fastfile`).
- "What's new" in both stores (and TestFlight) comes from the tag's GitHub Release notes, read by each lane when it runs and turned into plain text by `Mobile/fastlane/release_notes.rb` (tests: `ruby Mobile/fastlane/test/release_notes_test.rb`); the tag message is the fallback.
- The display version is the tag's numbers (`ApplicationDisplayVersion` = `_SssklNumericVersion`). The build number is run number + 1000 (`-p:ApplicationVersion`).
- iOS jobs run on the `xcode-27` runner image with Xcode 27.2; it has no .NET 11, so `setup-dotnet` installs it.
- Setup, secrets and maintenance are in `docs/mobile-release.md`.

## Error monitoring (Sentry)

Sentry org `scouting-wilo` (EU region). One project per app: `ssskl-api`, `ssskl-frontend`, `ssskl-mobile`. The DSNs are public client keys and are committed.

**Where each app sets it up**
- **API:** `Sentry.AspNetCore`, configured in `SSSKL.Web/Program.cs` and the `Sentry` section of `appsettings.json`.
  - Sentry is off in the IntegrationTest and E2E environments (`IsTestLike()`).
  - Exceptions that `GlobalExceptionHandler` maps to 4xx are filtered out.
- **SPA:** `@sentry/angular`, set up in `Frontend/src/sentry.ts` and called from `main.ts` before bootstrap. `app.config.ts` provides the error handler and `TraceService`.
  - Sentry is off in automated browsers (`navigator.webdriver`), so Playwright and Vitest runs don't report.
  - Events carry an `embedded` tag, true inside the mobile app.
- **Mobile app:** `Sentry.Maui`, set up with `UseSentry` in `MauiProgram.cs`.
  - Sentry is off on Firebase Test Lab devices (`Services/TestLab`), i.e. Google Play's pre-launch robot, whose own Material classes crash the app there.

**Releases**
- All three use the app version (the release tag, see below): `SSSKL.Web@<v>`, `SSSKL.Mobile@<v>` and `ssskl-frontend@<v>`. The SPA's is computed in `Frontend/sentry-release.js` (from `APP_VERSION`) and injected by `ng-env.js`.

**Readable stack traces**
- Uploads only run when `SENTRY_AUTH_TOKEN` is set. It's a repository secret holding a Sentry organization auth token.
- **API:** the Release `dotnet publish` in `master_sssklv2-app.yml` uploads PDBs and sources. The settings are in `Backend/SSSKL.Web/SSSKL.Web.csproj`.
- **SPA:** production builds emit hidden source maps. `postbuild` (`Frontend/sentry-sourcemaps.js`, Sentry CLI 4 from the `sentry` npm package) injects Debug IDs, uploads the maps, then deletes all `.map` files so they're never deployed. Injecting changes JS files, so it rehashes `ngsw.json` afterwards (otherwise service-worker updates never install). A Sentry failure only prints a `::warning::`; the build still succeeds.
- **Mobile app:** `SSSKL.Mobile.csproj` uploads symbols in Release builds that have the token set. `mobile.yml` doesn't pass the token, because those builds aren't shipped; `mobile-release.yml` does.

## Versioning & deployment

- The version comes from the git tag; never edit it by hand. `Directory.Build.props` defaults `Version` to `0.0.0` and derives `InformationalVersion`/`AssemblyVersion`/`FileVersion` from it, so `-p:Version=X.Y.Z` sets all four. `Frontend/package.json` stays `0.0.0`; the SPA gets `APP_VERSION` at build time (`ng-env.js` → `CURRENT_APP_VERSION` in `core/services/app-version.service.ts`).
- Release: `git tag vX.Y.Z && git push origin vX.Y.Z` on master. `.github/workflows/version.yml` turns the tag into the version (and fails for a tag that isn't on master). Only a stable `vX.Y.Z` deploys the backend to Azure App Service (`master_sssklv2-app.yml`, deploy job in GitHub environment `production`) and the frontend to Azure Static Web Apps; a plain `master` push deploys nothing to Azure.
- Docker: `Backend/Dockerfile` (API) and `Frontend/Dockerfile` (SPA served by Caddy, `Frontend/Caddyfile` proxies `/api` and `/hubs` to the API) are built from the repo root. The `image` jobs in `dotnet.yml` and `frontend-ci.yml` push them to `ghcr.io/scouting-wilo/ssskl-api` and `ssskl-frontend` after the tests: `master`/`sha-*` on master, `X.Y.Z`/`X.Y`/`latest` for a stable tag. `docker-compose.yml` runs the full stack (SQL Server; uploads as files in the `api-data` volume), `docker-compose.external.yml` only API + frontend on Azure SQL/Blob Storage; settings in `.env` (`.env.example`). The image sets `DataProtection__KeysPath=/data/keys` (keys survive restarts), `Storage__Provider=LocalFile` with `Storage__LocalRoot=/data/blobs`, and `Azure__SignalR__Enabled=false`; `Hosting:AllowHttp` (`ALLOW_HTTP`) relaxes Secure-only cookies for plain-HTTP tries. See `docs/docker.md`.
- Commits follow Conventional Commits (`feat:`, `fix:`, `chore:`).
