# Mobile app releases

How the MAUI app (`Mobile/`) gets to TestFlight, the App Store and Google Play. The design and the decisions behind it are in [mobile-release-plan.md](mobile-release-plan.md).

## How a release works

`.github/workflows/mobile-release.yml` runs for every release tag `vX.Y.Z` on master, the same tag that deploys the API and SPA:

```
build-android ──► android-internal (approve) ──► android-production (approve, stable tags only)
                                                                 └─► android-github (signed .apk on the GitHub release, for Obtainium)
build-ios     ──► ios-testflight   (approve) ──► ios-app-store      (approve, stable tags only)
```

1. **Build** (no approval): each app is tested (Core), built, signed and stored as a workflow artifact (`android-aab`, `ios-ipa`). Symbols go to Sentry (`ssskl-mobile`) and to the stores: the `.ipa` carries a `Symbols/` folder for App Store Connect (the build fails without it), and the Android job zips the unstripped Native AOT library (`native-debug-symbols.zip`, uploaded with the bundle as native debug symbols); the R8 mapping for Java frames is already inside the `.aab`.
2. **Testing** (approve in the run): the `.aab` goes to the Play **internal testing** track; the `.ipa` goes to **TestFlight** for internal testers.
3. **Production** (approve after testing): the same build is promoted from internal testing to **production** (Google reviews it), and attached to a new App Store version that is **submitted for App Review**. After Apple approves it, press *Release* in App Store Connect. Only once the Play production deployment was approved and succeeded does `android-github` attach the signed universal `.apk` to the tag's GitHub release as `SSSKL-<version>.apk` (see [Obtainium](#obtainium)); rejecting it publishes no `.apk` either.

A pre-release tag (`v1.5.0-rc.1`) stops after step 2. If a release needs no new app, reject its pending approvals; a pending approval expires after 30 days.

**What's new**: each store job reads the GitHub Release notes of the tag when it runs (after its approval) and puts them, as plain text, in the Play release notes (internal testing, and again on promotion to production; max 500 characters), TestFlight's *What to Test* and the App Store's *What's New* (every language of the listing, max 4000; Apple refuses it on the app's very first version). `Mobile/fastlane/release_notes.rb` turns GitHub's generated notes into one `• Change` line per `feat`/`fix` entry: the `## What's Changed` heading, authors, PR links, the *Full Changelog* line, Dependabot bumps and `chore`/`ci`/`docs`/`test`/`build`/`refactor`/`style` entries go; hand-written notes keep their text without the Markdown. Longer notes are cut at a line boundary with `…`. So publish (or edit) the release before approving a store job; without a release, or when the notes are empty, the tag message is used. Check the result with `ruby -I Mobile/fastlane -e 'require "release_notes"; puts ReleaseNotes.to_store_text(STDIN.read, limit: 500)' < notes.md`; the tests are `ruby Mobile/fastlane/test/release_notes_test.rb`.

**Versions**: the display version is the tag's numbers (`1.5.0`, also for `1.5.0-rc.1`). The build number (iOS `CFBundleVersion`, Android `versionCode`) is the workflow's run number + `BUILD_NUMBER_OFFSET` (1000). It is the same on both platforms and shows in the job summaries.

**Retry**: re-run the failed job from the run page; it reuses the artifact and build number. To start over for a tag: Actions → Mobile release → Run workflow → pick the tag. That gives a new build number.

## One-time setup

### Apple
1. Enrol **Scouting Wilo** in the Apple Developer Program as an organisation (needs a D-U-N-S number; €99/year).
2. Certificates, Identifiers & Profiles:
   - Register the App ID `nl.scoutingwilo.ssskl` with the **Associated Domains** capability (passkey sign-in and universal links: the app's `webcredentials:` and `applinks:ssskl.scoutingwilo.nl` entitlements) and **Push Notifications** (`aps-environment`), all in `Platforms/iOS/Device.entitlements`. Without either capability the profile won't sign the app.
   - Give it the **App Groups** capability with the group `group.nl.scoutingwilo.ssskl` (create the group under Identifiers > App Groups first): the home-screen widget reads the app's snapshot from it (`com.apple.security.application-groups` in `Device.entitlements`).
   - Register a second App ID, `nl.scoutingwilo.ssskl.widget` (the widget extension), with **App Groups** and the same group.
   - Create an **App Store** provisioning profile for each App ID (regenerate a profile after adding a capability). CI downloads both, so they never go in a secret.
   - Put the Team ID (Membership details) in `Frontend/public/.well-known/apple-app-site-association` (`<TeamID>.nl.scoutingwilo.ssskl`), so iOS lets the app use the site's passkeys and open its links (under both `applinks` and `webcredentials`).
   - Create an **Apple Distribution** certificate and export it from Keychain Access as a `.p12` with a password.
3. App Store Connect → Users and Access → Integrations: create an **API key** with role *App Manager* and download the `.p8`. Note its Key ID and the Issuer ID.
4. App Store Connect → Apps → **New app**: name SSSKL, bundle ID `nl.scoutingwilo.ssskl`, primary language Dutch.
   Once the app is live, put its Apple ID (App Information) in `APP_STORE_ID` (`Frontend/src/app/core/config/app-stores.ts`, shows the App Store badge on the logged-out home page) and uncomment the `apple-itunes-app` meta tag in `Frontend/src/index.html` with the same ID (Safari's smart app banner).
5. Fill in the App Store listing:
   - App Privacy: match `Mobile/SSSKL.Mobile/Platforms/iOS/PrivacyInfo.xcprivacy`.
   - Age rating, privacy policy URL and support URL.
   - iPhone 6.9" screenshots.
   - App Review information: a demo account with only the **Reviewer** role (it sees what members see but can't order or change shared data; it can still edit and delete its own account, which Apple requires) and a note that the saldo pays for drinks at the club, outside the app. Account deletion in the app archives the account: personal data is anonymised, orders stay for the bookkeeping, and it needs a saldo of € 0,00.
6. Request **Unlisted App Distribution** (Apple's request form), so the app is only reachable by its link.
7. TestFlight: create an internal testing group with the testers.

### Google
1. Create a Google Play Console account for **Scouting Wilo** as an organisation (needs a D-U-N-S number; $25 once).
2. Create the app. Its package name is set by the first upload (`nl.scoutingwilo.ssskl`). Keep **Play App Signing** on.
3. Create the **upload keystore** once and keep it, and its passwords, in a password manager:
   ```bash
   keytool -genkeypair -v -keystore ssskl-upload.keystore -alias ssskl-upload \
     -keyalg RSA -keysize 4096 -validity 10000
   ```
4. Google Cloud: create a **service account** and a JSON key. In Play Console → Users and permissions, invite its e-mail with *Release apps to testing tracks* and *Release to production* for this app.
5. Internal testing: add the testers (e-mail list or Google group).
6. Fill in the store listing, Data safety, content rating, target audience and **app access** sections, using the same demo account.
7. **First upload by hand.** The Play API can't upload an app's first build. Push a pre-release tag (or run the workflow on one), download the `android-aab` artifact from the run, and upload it to internal testing in Play Console. From then on the workflow does it.

### GitHub
Settings → Environments. Restrict every environment to tags matching `v*` (*Deployment branches and tags → Selected*). Add **Ricardo** as required reviewer to the four store environments, and leave *Prevent self-review* off.

| Environment | Reviewers | Secrets |
|---|---|---|
| `mobile-signing` | none | `ANDROID_KEYSTORE_BASE64` (`base64 -i ssskl-upload.keystore`), `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS` (`ssskl-upload`), `ANDROID_KEY_PASSWORD`, `IOS_DIST_CERT_P12_BASE64` (`base64 -i dist.p12`), `IOS_DIST_CERT_PASSWORD`, `ASC_KEY_ID`, `ASC_ISSUER_ID`, `ASC_KEY_P8` (the `.p8` file contents) |
| `ios-testflight` | Ricardo | `ASC_KEY_ID`, `ASC_ISSUER_ID`, `ASC_KEY_P8` |
| `ios-app-store` | Ricardo | `ASC_KEY_ID`, `ASC_ISSUER_ID`, `ASC_KEY_P8` |
| `android-internal` | Ricardo | `GOOGLE_PLAY_SERVICE_ACCOUNT_JSON` (the whole JSON file) |
| `android-production` | Ricardo | `GOOGLE_PLAY_SERVICE_ACCOUNT_JSON` |

Push notifications (see [push-notifications.md](push-notifications.md)): repository secret `GOOGLE_SERVICES_JSON` (Firebase's `google-services.json`) is written into the Android build that goes to internal testing and production; the release fails without it. The iOS build always carries the push entitlement (see the App ID above).

Event maps: the event page shows a small map of the event's location (MapKit on iOS, no key needed; the Google Maps SDK on Android). Android needs repository secret `GOOGLE_MAPS_ANDROID_API_KEY`; without it the release only warns, and the app still offers "Bekijk op kaart" and "Route plannen" in the phone's maps app but shows no map. To create the key, in the Google Cloud project of the site's `GoogleMapsApiKey`:
1. Enable **Maps SDK for Android** (free for mobile map loads).
2. Create an API key, restrict its API to Maps SDK for Android and its application to *Android apps*: package `nl.scoutingwilo.ssskl` with the SHA-1 of the Play app signing key (Play Console → Test and release → App integrity) and of the upload key (`keytool -list -v -keystore ssskl-upload.keystore`; the Obtainium `.apk` and local release builds are signed with it).
3. Save it as the `GOOGLE_MAPS_ANDROID_API_KEY` repository secret. For a local build with a map: `-p:SssklGoogleMapsAndroidKey=<key>` (add your debug keystore's SHA-1 to the key, or use an unrestricted test key).

Optional repository variable: `ANDROID_PRODUCTION_ROLLOUT`, for example `0.2` for a staged rollout to 20% of users. Without it, the release goes to everyone. `SENTRY_AUTH_TOKEN` is already a repository secret.

## Obtainium

[Obtainium](https://github.com/ImranR98/Obtainium) installs and updates Android apps straight from their GitHub releases. Every stable release tag gets the signed universal `.apk` (arm64 and x86_64) built for Google Play, attached to the GitHub release `vX.Y.Z` as `SSSKL-X.Y.Z.apk`, after the Google Play production deployment was approved and succeeded. Obtainium users therefore get the same build as Play users, and never a build that only reached internal testing. If you haven't created the release by hand yet, the job creates it with generated notes. Pre-release tags publish no `.apk`, because they never reach production.

Users add the app with this link (opens Obtainium, or its web page if Obtainium isn't installed):
<https://apps.obtainium.imranr.dev/redirect?r=obtainium://add/https://github.com/Scouting-Wilo/SSSKL>
Or in Obtainium: *Add app* → `https://github.com/Scouting-Wilo/SSSKL`.

**Signing:** the `.apk` is signed with the **upload key**, but Play App Signing re-signs Play installs with Google's app signing key. Android only updates an app with the same signature, so a user can't switch between Play and Obtainium without uninstalling (that wipes the app's login). The `android-github` job summary shows the certificate's SHA-256 fingerprint, for anyone who wants to verify the download (e.g. with AppVerifier).

## Quick actions and the home-screen widget

**Quick actions** (long-press on the app icon: Kassa, Mijn saldo, Evenementen, Vingeren) work on both platforms and need no store or signing setup: Android dynamic shortcuts (Android 7.1+) and iOS home screen quick actions. The app sets them after sign-in and removes them on sign-out (Presentation's `Navigation/QuickActionMenu`, `Services/QuickActionPlatform`).

**Widget.** Both platforms have the home-screen widget *SSSKL saldo*: the saldo, the next event you said yes to and when the app last updated it. A tap opens Mijn saldo; a tap on the event opens the event (iOS: medium size only, a small widget has one tap target). Signed out it says *Log in in de app*. Neither store needs anything for it; mention it in the listings if you like.

- **Android**: an App Widget (`Platforms/Android/SaldoWidgetProvider`) that reads the snapshot from its own SharedPreferences file.
- **iOS**: a WidgetKit extension in Swift (`Mobile/SSSKL.Mobile.Widget`, sizes small and medium). The app writes Core's `HomeWidgetSnapshot` into the App Group's `UserDefaults` (`Services/HomeWidget`) and then asks WidgetKit to reload the widget through the widget's own framework (`SSSKLWidgetCore`, which exposes `WidgetCenter` to Objective-C as `SSSKLWidgetReloader`; .NET has no binding for it). The extension formats the snapshot in Dutch the same way the app does (`Core/WidgetContent.swift` mirrors Presentation's `HomeWidgetView`). Its taps open `nl.scoutingwilo.ssskl://open?path=<route>`, the app's own URL scheme (`Info.plist`), which `Services/LaunchActionReceiver` hands to Core's `LaunchActions` (native pages only).

**Building the iOS widget.** `SSSKL.Mobile.csproj` runs `Mobile/SSSKL.Mobile.Widget/build.sh` before it assembles the app: `xcodebuild` builds the extension and the framework, unsigned, for the build's SDK and architecture into `obj/`, and the .NET build embeds them (`PlugIns/SSSKLWidget.appex`, `Frameworks/SSSKLWidgetCore.framework`) and signs them with the app. So every iOS build needs Xcode, which it already did; `-p:SssklWidget=false` leaves the widget out. The Xcode project is generated from `project.yml` with [XcodeGen](https://github.com/yonaskolb/XcodeGen) and committed, so building needs only Xcode; after changing `project.yml` run `xcodegen` in that folder (`brew install xcodegen`). Open `SSSKLWidget.xcodeproj` in Xcode to work on the widget with SwiftUI previews; its Swift tests run in CI (`mobile.yml`, *Test the widget*) and locally with:

```bash
xcodebuild test -project Mobile/SSSKL.Mobile.Widget/SSSKLWidget.xcodeproj -scheme SSSKLWidget -destination 'platform=iOS Simulator,name=iPhone 17e'
```

**Signing.** Simulator builds are signed ad hoc with `Platforms/iOS/Simulator.entitlements` (the App Group, and the keychain group the SDK would otherwise add), so the widget works there without an Apple Developer account. Device builds need the setup above: the App Group on both App IDs and a profile for each. The release build downloads the widget's profile and passes it as `-p:SssklWidgetProvisioningProfile`; `build.sh` embeds it in the extension and adds its App ID and team to the extension's entitlements, which .NET only does for the app itself. A Debug build on your own iPhone needs a development profile for the widget, passed the same way. Until the App IDs have the App Groups capability, device builds don't sign. This path has not run yet (no Apple Developer account at the time it was written): check the first TestFlight build's widget.

## Store screenshots and graphics

`Mobile/screenshots/screenshots.sh` generates the phone screenshots for both stores into `Mobile/screenshots/output/<platform>/<theme>/`:

```bash
brew install mobile-dev-inc/tap/maestro                          # once
Mobile/screenshots/screenshots.sh --theme both                   # Android (1080×2160, the most Google Play allows is 2:1)
Mobile/screenshots/screenshots.sh --platform ios --theme both    # iPhone 6.9" simulator (iPhone 17 Pro Max, 1320×2868)
# more options: --avd NAME, --device "iPhone 16 Pro Max", --skip-build, --output DIR, --fastlane
```

It starts the API in the E2E environment with `E2E:DemoData=true` (fictional members, products, orders, events, quotes and achievements from `Backend/SSSKL.Web/Registrations/DemoDataSeeder.cs`, in a throwaway SQLite database) on :5253, and the SPA (`start:mobile`) on :4300. It then boots the emulator or simulator (or uses the connected Android device), installs a Debug build and runs the Maestro flow `Mobile/screenshots/flow.yaml`. That flow signs in as `lotte` and visits the screens; the steps that differ per platform (the login fields, going back, the iOS picker's Done button) are in `runFlow` blocks with a `platform` condition, and `back.yaml` goes back one page. Afterwards the script restores the device's screen size, status bar and dark mode. On iOS it also resets the simulator's keychain before each run, because `clearState` keeps the previous run's tokens there. Port 4300 must be free. Logs are in `output/<platform>/logs/`. Change the screens in `flow.yaml`; Google Play takes at most 8 phone screenshots, the App Store 10.

The app is iPhone only (D5 in the plan), so App Store Connect needs only the 6.9" iPhone set; it scales that down for smaller iPhones.

**Uploading.** With `--fastlane` the script also copies the light screenshots to where the listing lanes read them: `Mobile/fastlane/metadata/android/nl-NL/images/phoneScreenshots/` and `Mobile/fastlane/screenshots/nl-NL/` (both gitignored). Then, from `Mobile/` with the store credentials in the environment:

```bash
bundle exec fastlane android listing_images        # feature graphic, icon and phone screenshots to Play
bundle exec fastlane android listing_texts         # title, short and full description to Play
bundle exec fastlane ios listing_screenshots       # screenshots to the App Store version being prepared
```

Or upload the files by hand in Play Console and App Store Connect. The release lanes never touch the listing.

**Google Play texts.** The Dutch listing texts are committed in `Mobile/fastlane/metadata/android/nl-NL/`: `title.txt` (at most 30 characters), `short_description.txt` (80) and `full_description.txt` (4000). Change them there and upload them with `listing_texts`, or paste them into Play Console.

**Google Play graphics.** The feature graphic (1024×500) and the 512×512 Play icon are committed in `Mobile/fastlane/metadata/android/nl-NL/images/` (`featureGraphic.png`, `icon.png`). They are rendered from `Mobile/screenshots/store-graphics/*.html` and the app icon's artwork; after changing either, run `node Mobile/screenshots/store-graphics/render.mjs` from the repo root.

**GitHub graphics.** The README banner and the repository's social preview use the same look: `docs/branding/banner.png` and `social-preview.png`, rendered from `docs/branding/*.html` by `node docs/branding/render.mjs`. The social preview isn't read from the repository: upload `social-preview.png` in the repository settings (General > Social preview) after changing it.

## Maintenance

- **Xcode**: .NET for iOS needs one exact Xcode. When the iOS workload moves on, update `XCODE_APP` in `mobile-release.yml` and the *Select Xcode* step in `mobile.yml`. Both run on the `xcode-27` runner image, which has no .NET 11, so `setup-dotnet` installs it.
- **Distribution certificate**: it expires after a year. Create a new one and replace `IOS_DIST_CERT_P12_BASE64` and `IOS_DIST_CERT_PASSWORD`. The provisioning profile has to be regenerated for the new certificate (in the developer portal); CI then downloads it.
- **Upload keystore lost**: ask Google to reset the upload key in Play Console (App integrity). The app signing key stays with Google.
- **Android Native AOT**: if a Release build misbehaves only with AOT, add `-p:SssklAndroidAot=false` to the Android *Publish* step.
- **Target API level**: Google Play raises the required target SDK every year (August). A newer MAUI version normally raises it too; check the Play Console warnings.
- **fastlane**: pinned in `Mobile/Gemfile.lock`. Update it with `cd Mobile && bundle update fastlane`. The lanes are in `Mobile/fastlane/Fastfile`.
