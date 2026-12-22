# Copyright and additional permissions

SSSKL
Copyright (C) 2026 Ricardo Tillemans and the SSSKL contributors

This program is free software: you can redistribute it and/or modify it under the terms of the GNU Affero General
Public License as published by the Free Software Foundation, either version 3 of the License, or (at your option)
any later version.

This program is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; without even the implied
warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the GNU Affero General Public License for more
details.

You should have received a copy of the GNU Affero General Public License along with this program (LICENSE.txt). If
not, see <https://www.gnu.org/licenses/>.

Versions released before this license took effect (up to and including the last release tagged under the MIT
License) remain available under the MIT License.

## Additional permissions under GNU AGPL version 3 section 7

The following additional permissions apply to SSSKL. Anyone who conveys a modified version may remove them from
their version, as section 7 allows.

### 1. Platform libraries

If you modify this Program, or any covered work, by linking or combining it with a platform library that is not
under a license compatible with the GNU AGPL, the licensors of this Program grant you additional permission to
convey the resulting work, provided that the Corresponding Source of the parts of the work that are not the
platform library is offered under the GNU AGPL. A "platform library" is a library provided by an operating system
or device platform vendor, or by its official app ecosystem, that the mobile app needs to run on that platform or
to use its services, such as:

- Apple's iOS and iPadOS SDK frameworks;
- Google Play services, Firebase Cloud Messaging and the Google Maps SDK for Android;
- the AndroidX and Microsoft .NET for Android and iOS libraries and bindings to the above.

### 2. App store distribution

The licensors of this Program grant you additional permission to convey the mobile app (unmodified or modified)
through an app store or similar distribution service (such as Apple's App Store and TestFlight, or Google Play) whose
terms of service or usage rules impose restrictions on recipients (for example on the number of devices, copying,
or reverse engineering) beyond those of the GNU AGPL, provided that the Corresponding Source of the app is offered
to every recipient under the GNU AGPL, free of charge, for example through a link in the app or its store listing.
These store terms are not "further restrictions" in the sense of section 10 for the purpose of this permission.

## Build and release tools

Tools that only build, test or release SSSKL are not part of the Program and are never conveyed with it, so their
licenses don't need to be compatible with the GNU AGPL. They include fastlane and its Ruby gems (`Mobile/Gemfile`,
which upload the signed mobile apps to the app stores) and the Sentry CLI (the `sentry` npm package, which uploads
source maps and debug symbols). The license check (`.github/workflows/license-check.yml`) accepts them.

## Contributions

Contributions are accepted under the same license and additional permissions, with a Developer Certificate of
Origin sign-off; see [CONTRIBUTING.md](CONTRIBUTING.md).
