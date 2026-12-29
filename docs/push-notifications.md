# Push notifications

Users get push messages in two ways, with the same content:

- **Web push** in the browser (service worker, VAPID keys `VapidDetails:*`), as before.
- **The mobile app**: Firebase Cloud Messaging (FCM) on Android, Apple Push Notification service (APNs) on iOS. The app registers its token with `POST /api/v1/notifications/devices` after sign-in and on every start, and removes it with `POST /api/v1/notifications/devices/unregister` on sign-out.

Every push is also an in-app notification (the Notificaties tab, `/notifications`). Tapping a push opens its link.

## What pushes, and the settings

| Type (`NotificationType`) | When | Link |
|---|---|---|
| `Orders` | someone orders for you | `/orders/personal` |
| `LowBalance` | your saldo drops below the threshold, and weekly while it stays below `SaldoReminderThreshold` | `/orders/saldo` |
| `MonthlyStatement` | from 09:00 on the 1st (until the 3rd, once a month, `MonthlyStatementSentFor`): last month's orders, top-ups, charges, transfers and refunds, and your saldo now; only members with saldo changes that month | `/orders/saldo` |
| `NewEvents` | a new event you may join (its roles, like the reminders), not to its creator; one for a repeated series | `/events/<id>` |
| `EventReminders` | 24 hours before an event, if you said yes or haven't answered (and can see it); and when an event you said yes or maybe to moves (start or place changes) or is deleted before it ended | `/events/<id>`, `/events` when called off |
| `EventPolls` | a new date poll you may answer, and a day before its deadline if you haven't answered yet | `/events/polls/<id>` |
| `Reactions` | comments on your event, replies to your comment | `/events/<id>` |
| `Quotes` | a new quote (when its author ticks "send notification") | `/quotes` |
| `Achievements` | you earned an achievement | `/achievements` |
| `LowStock` | admins: a product whose stock is tracked reaches the threshold | `/admin/products` |
| `AdminAlerts` | admins (the actor included): someone is made admin, a top-up above `LargeTopUpAlertThreshold` either way, a member is deleted (by an admin or themselves), an admin turns 2FA off or removes their last passkey. Also emailed to every admin, whatever the push setting (`Shared/AdminAlerts`) | `/admin/audit` |
| `General` | admin messages, job results, and "Je account is goedgekeurd" when an admin approves a pending account (also emailed, `IMemberEmailSender`) | as sent, `/pos` |

Users turn push off per type (not `General`) in the settings: the website's settings page and the app's native settings (`GET/PUT /api/v1/notifications/preferences`). The in-app notification is still created.

The app asks for notification permission as soon as the tabs show after sign-in (also in an Android build without Firebase, which then gets no token). Its settings page shows whether notifications are allowed on the phone, with a button that asks for permission while that hasn't happened and otherwise opens the phone's notification settings for the app; the status is checked again when the app comes back from there.

Thresholds are global settings (admin → Globale instellingen): `LowBalanceThreshold` (euro, default 5), `SaldoReminderThreshold` (euro, default 0: the weekly reminder goes to everyone whose saldo stays below it, e.g. -20 for only large debts) `LowStockThreshold` (default 5) and `LargeTopUpAlertThreshold` (euro, default 100; 0 or empty turns the admin alert off).

Pushes go out after the response: `Shared/UserNotifier` stores the in-app notification, then hands the push to `IPushDispatcher`, which the API implements with `Web/Services/BackgroundPushDispatcher` (on `Web/Services/BackgroundWorkQueue`, an in-memory queue run one job at a time that also sends the admin alert emails; on shutdown it sends what is left while the host allows). Before this an order on the kiosk waited for each member's push, a few hundred milliseconds apiece. A failed push is logged ("Sending push notification to user ... failed in the background") and doesn't stop the others. The test environments, and `Push__Background=false`, send inline (`Shared/InlinePushDispatcher`).

Event reminders and the weekly saldo reminder are sent by `ScheduledNotificationsService` in the API every 10 minutes (`SendScheduledNotificationsCommand`). Each reminder is marked before it is sent (`Event.ReminderSentOn`, `ApplicationUser.LowBalanceNotifiedOn`), so it goes out once. With more than one API instance, turn the scheduler off on all but one: `Notifications__Scheduler__Enabled=false`.

App push tokens that the app hasn't registered again (it does on every start) for `RetentionPushTokensDays` days (default 180) are deleted by the nightly data retention cleanup (`DataRetentionService`). Browser subscriptions have no "last seen" time, so they are only removed when the push service rejects them (410/404) or the user turns push off.

## Setting up Android (FCM)

1. Create a Firebase project (console.firebase.google.com) and add an Android app with package `nl.scoutingwilo.ssskl`.
2. Download its `google-services.json`:
   - for local builds, put it at `Mobile/SSSKL.Mobile/Platforms/Android/google-services.json` (gitignored);
   - for CI and releases, store its contents as the repository secret `GOOGLE_SERVICES_JSON`. `mobile.yml`'s Android build and the release workflow write the file and fail when it isn't valid JSON or has no Android app with the app's package name. The release workflow also fails without the secret, since its build goes to internal testing and production unchanged.
   Without the file the app builds and runs, just without push.
3. In Firebase → Project settings → Service accounts, generate a private key (JSON). Set it on the API as `Push__Fcm__CredentialsJson` (the JSON itself; App Service setting) or point `Push:Fcm:CredentialsFile` at the file.

## Setting up iOS (APNs), once the Apple Developer account exists

1. In the Apple Developer portal, enable **Push Notifications** on the App ID `nl.scoutingwilo.ssskl` before generating the App Store provisioning profile (the build needs it to sign).
2. Create an APNs key (Keys → +, Apple Push Notifications service) and download the `.p8` file. Set on the API:
   - `Push__Apns__KeyId` (the key's id), `Push__Apns__TeamId`, `Push__Apns__PrivateKey` (the `.p8` contents);
   - `Push__Apns__UseSandbox=true` only for an API that serves Debug builds; TestFlight and App Store builds use the production gateway.
3. Nothing to set in the app: device builds always carry the `aps-environment` entitlement (`Platforms/iOS/Device.entitlements` for Release, `DeviceDevelopment.entitlements` otherwise). Simulator builds have none, so push registration fails there and the app runs without push.

A platform without credentials on the API is skipped (metric `sssklv2.push.sent` with `outcome=not_configured`). Tokens that FCM or APNs reject as unregistered are deleted.
