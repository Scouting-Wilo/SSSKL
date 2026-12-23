import { Injectable, computed, inject } from '@angular/core';
import { toObservable } from '@angular/core/rxjs-interop';
import { CanActivateFn, Router } from '@angular/router';
import { filter, map, take } from 'rxjs';
import { AuthService } from '../auth/auth.service';

/**
 * The main features admins can switch off (Globale instellingen → Functies, global setting `DisabledFeatures`).
 * Same names as the API's `AppFeatures`; `disabledFeatures` on GET /me lists the ones that are off.
 */
export const APP_FEATURES = ['quotes', 'events', 'eventPolls', 'saldoTransfers', 'achievements', 'yearInReview', 'chooser', 'productWishes', 'giftDraws'] as const;
export type AppFeature = (typeof APP_FEATURES)[number];

/** The global setting that holds the switched-off features, comma-separated. */
export const DISABLED_FEATURES_SETTING = 'DisabledFeatures';

/** The switched-off features of a stored setting value: known names only, any case. */
export function parseDisabledFeatures(value: string | null | undefined): AppFeature[] {
  const names = (value ?? '').split(',').map(n => n.trim().toLowerCase()).filter(Boolean);
  return APP_FEATURES.filter(f => names.includes(f.toLowerCase()));
}

/** Which features are on for the signed-in user (everything while signed out or still loading). */
@Injectable({ providedIn: 'root' })
export class FeatureSwitchService {
  private readonly auth = inject(AuthService);

  /** The switched-off features from GET /me. */
  readonly disabled = computed<readonly string[]>(() => this.auth.currentUser()?.disabledFeatures ?? []);

  isEnabled(feature: AppFeature): boolean {
    return !this.disabled().includes(feature);
  }
}

/**
 * Sends a page of a switched-off feature to the home page. Waits for the current user, so a reload on such a
 * page is caught too. Signed out it lets the page through: the API refuses a switched-off feature itself.
 */
export function featureGuard(feature: AppFeature): CanActivateFn {
  return () => {
    const auth = inject(AuthService);
    const router = inject(Router);
    return toObservable(auth.isInitialized).pipe(
      filter(initialized => initialized),
      take(1),
      map(() => (auth.currentUser()?.disabledFeatures ?? []).includes(feature) ? router.createUrlTree(['/']) : true),
    );
  };
}
