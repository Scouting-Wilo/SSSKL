# Security headers of the SPA

The SPA's response headers are set in two places that must stay the same:

- `Frontend/src/staticwebapp.config.json` (`globalHeaders`) for Azure Static Web Apps
- `Frontend/Caddyfile` for the Docker image

## Content-Security-Policy

Two policies are sent:

- **Enforced** (`Content-Security-Policy`): `frame-ancestors 'none'; object-src 'none'; base-uri 'self'`.
- **Report-only** (`Content-Security-Policy-Report-Only`): the full policy below. Browsers block nothing for it;
  they send a report for everything it would block.

| Directive | Allows | Why |
|---|---|---|
| `script-src` | `'self'`, `challenges.cloudflare.com`, `maps.googleapis.com`, `maps.gstatic.com` | the app, Turnstile, the Google Maps loader |
| `style-src` | `'self' 'unsafe-inline'`, `fonts.googleapis.com` | Optimus UI (PrimeNG-based) and Google Maps add inline styles |
| `img-src` | `'self' data: blob: https:` | uploads (previews are `blob:`), map tiles, images in announcements |
| `font-src` | `'self' data:`, `fonts.gstatic.com` | PrimeIcons, Google Maps |
| `connect-src` | `'self'`, the Sentry ingest host, `*.service.signalr.net` (https and wss), `maps.googleapis.com`, `places.googleapis.com` | API, Sentry, Azure SignalR (the live display), Places autocomplete |
| `frame-src` | `challenges.cloudflare.com` | the Turnstile widget |
| `worker-src` | `'self' blob:` | the Angular service worker |
| `object-src`, `base-uri`, `form-action`, `frame-ancestors` | `'none'` / `'self'` | no plugins, no `<base>` hijacking, no framing |

The production build has no inline scripts: `angular.json` turns off critical CSS inlining
(`optimization.styles.inlineCritical: false`), whose `<script>` would need `'unsafe-inline'`.

### Reports

`report-uri` and `report-to` (with `Reporting-Endpoints`) point at Sentry's security endpoint of the
`ssskl-frontend` project. Reports show up in Sentry as issues titled "Blocked '…' from '…'". Browser extensions
cause noise (`chrome-extension://`, `moz-extension://`, injected scripts); ignore those.

### Turning it on

When the reports only show noise for a couple of weeks of normal use (log in with Turnstile, pick an event
location on the map, open the live display):

1. Put the full policy in `Content-Security-Policy` (replacing the short one) in both files and remove
   `Content-Security-Policy-Report-Only`. Keep the `report-uri`/`report-to` directives: they report blocks too.
2. Check the mobile app: its WebView injects scripts natively (`WebSessionScript`), which CSP doesn't block, but
   test login, the forms and logout in the app anyway.

To check a policy locally, build (`npm run build`), serve `dist/SSSKL/browser` with the policy as an enforced
header and look for "Content Security Policy" messages in the browser console.

## Permissions-Policy

Turns off browser features the SPA never uses (camera, microphone, payment, USB, sensors, …) and keeps
`fullscreen`, `geolocation`, `web-share` and the passkey features (`publickey-credentials-*`) to the site itself.
A file input still offers the camera on phones: that is the OS picker, not the camera API.

## security.txt

`Frontend/public/.well-known/security.txt` ([RFC 9116](https://www.rfc-editor.org/rfc/rfc9116)) tells security
researchers where to report a vulnerability (`webmaster@scoutingwilo.nl`, the API's OpenAPI contact). Both
`staticwebapp.config.json` (`routes`) and the `Caddyfile` serve it as `text/plain`.

**Renew it every year:** the `Expires` field (now `2027-12-31T23:00:00.000Z`) must stay in the future, at most a year
ahead; scanners treat an expired file as missing. Move it a year on (ISO 8601, UTC) before it lapses, together with
`Contact` if the address changes.
