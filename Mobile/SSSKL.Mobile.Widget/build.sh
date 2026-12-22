#!/bin/bash
# Builds the iOS home-screen widget for the .NET app: the WidgetKit extension (SSSKLWidget.appex) and the framework
# it shares with the app (SSSKLWidgetCore.framework). SSSKL.Mobile.csproj runs this before it embeds both, so a
# plain `dotnet build -f net11.0-ios` builds the widget too; run it by hand only to check the Xcode side.
#
#   build.sh <iphonesimulator|iphoneos> <Debug|Release> <arch: arm64|x86_64> <output dir> [version] [build number]
#            [provisioning profile]
#
# The products land in <output dir>/Build/Products/<Debug|Release>-<sdk>/. xcodebuild never signs them: the .NET
# build signs the extension and the framework together with the app. The extension is signed with
# <output dir>/SSSKLWidget.entitlements: Widget/SSSKLWidget.entitlements, plus, for a device build with the
# extension's provisioning profile (App ID nl.scoutingwilo.ssskl.widget), the App ID and team from that profile,
# which is then embedded too (the App Store requires both; .NET only does this for the app itself).
set -euo pipefail

sdk="$1" configuration="$2" arch="$3" output="$4" version="${5:-1.0}" build="${6:-1}" profile="${7:-}"
here="$(cd "$(dirname "$0")" && pwd)"
case "$sdk" in
  iphonesimulator) destination="generic/platform=iOS Simulator" ;;
  iphoneos) destination="generic/platform=iOS" ;;
  *) echo "Unknown SDK $sdk" >&2; exit 1 ;;
esac

xcodebuild build \
  -project "$here/SSSKLWidget.xcodeproj" \
  -scheme SSSKLWidget \
  -sdk "$sdk" \
  -destination "$destination" \
  -configuration "$configuration" \
  -derivedDataPath "$output" \
  -quiet \
  ARCHS="$arch" ONLY_ACTIVE_ARCH=NO \
  ENABLE_DEBUG_DYLIB=NO ENABLE_PREVIEWS=NO \
  MARKETING_VERSION="$version" CURRENT_PROJECT_VERSION="$build" \
  CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO CODE_SIGN_IDENTITY=""

entitlements="$output/SSSKLWidget.entitlements"
cp "$here/Widget/SSSKLWidget.entitlements" "$entitlements"

if [ -n "$profile" ]; then
  appex="$output/Build/Products/$configuration-$sdk/SSSKLWidget.appex"
  decoded="$output/profile.plist"
  security cms -D -i "$profile" > "$decoded"
  app_id=$(/usr/libexec/PlistBuddy -c 'Print :Entitlements:application-identifier' "$decoded")
  team=$(/usr/libexec/PlistBuddy -c 'Print :Entitlements:com.apple.developer.team-identifier' "$decoded")
  if [[ "$app_id" != *.nl.scoutingwilo.ssskl.widget ]]; then
    echo "error: $profile is for $app_id, not the widget (<team>.nl.scoutingwilo.ssskl.widget)" >&2
    exit 1
  fi
  cp "$profile" "$appex/embedded.mobileprovision"
  /usr/libexec/PlistBuddy -c "Add :application-identifier string $app_id" "$entitlements"
  /usr/libexec/PlistBuddy -c "Add :com.apple.developer.team-identifier string $team" "$entitlements"
fi
