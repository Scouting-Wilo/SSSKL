import { HttpClient } from '@angular/common/http';
import { Observable, catchError, forkJoin, map, of } from 'rxjs';

/** Global setting: `false` hides the live display behind a black screen on the kiosk screensaver. */
export const SCREENSAVER_LIVE_DISPLAY_SETTING = 'KioskScreensaverLiveDisplay';
/** Global setting: `false` turns the screensaver's bouncing retro logo off. */
export const SCREENSAVER_BOUNCING_LOGO_SETTING = 'KioskScreensaverBouncingLogo';

/** What the kiosk screensaver shows; both on unless an admin switched them off. */
export interface ScreensaverSettings {
  liveDisplay: boolean;
  bouncingLogo: boolean;
}

/** A switch that is on unless it is stored as `false` (empty or never saved: on). */
export function settingIsOn(value: string | null | undefined): boolean {
  return value?.trim().toLowerCase() !== 'false';
}

/** Reads both switches; one that can't be read counts as on, like a fresh install. */
export function loadScreensaverSettings(http: HttpClient): Observable<ScreensaverSettings> {
  const read = (key: string) =>
    http.get<{ value: string } | null>(`/api/v1/GlobalSettings/${key}`).pipe(
      map((setting) => settingIsOn(setting?.value)),
      catchError(() => of(true)),
    );
  return forkJoin({
    liveDisplay: read(SCREENSAVER_LIVE_DISPLAY_SETTING),
    bouncingLogo: read(SCREENSAVER_BOUNCING_LOGO_SETTING),
  });
}
