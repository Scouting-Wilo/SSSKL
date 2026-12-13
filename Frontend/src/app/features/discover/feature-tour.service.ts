import { DestroyRef, Injectable, effect, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { EmbeddedService } from '../../core/services/embedded.service';

/** The route of the "Ontdek SSSKL" page. */
export const DISCOVER_PATH = '/discover';

/** Pages people land on after signing in or opening the site; a deep link elsewhere is never taken over. */
const LANDING_PATHS = new Set(['/', '/pos']);

/** Waits for the redirect after login (login -> /pos) before looking at the URL, like the achievement popup. */
export const FEATURE_TOUR_DELAY_MS = 500;

/**
 * "Ontdek SSSKL" opens by itself once: the first time a member (User role, not a kiosk) lands on the site, and
 * once more after an admin resets it for everyone. The API keeps whether it was seen (`featureTourPending` on
 * `/me`), so it shows once across the website and the app. Not in the mobile app, which opens its own page.
 */
@Injectable({ providedIn: 'root' })
export class FeatureTourService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly embedded = inject(EmbeddedService).isEmbedded;
  private opened = false;

  /** Starts watching the signed-in user; call once at start-up. */
  start(): void {
    if (this.embedded) return;
    const destroyRef = inject(DestroyRef, { optional: true });
    let timer: ReturnType<typeof setTimeout> | undefined;
    destroyRef?.onDestroy(() => clearTimeout(timer));
    effect(() => {
      const user = this.auth.currentUser();
      if (!user?.featureTourPending || this.opened) return;
      const roles = user.roles ?? [];
      if (!roles.includes('User') || roles.includes('Kiosk')) return;
      clearTimeout(timer);
      timer = setTimeout(() => this.openIfLanding(), FEATURE_TOUR_DELAY_MS);
    });
  }

  /** Records that the page was seen; it then no longer opens by itself, on any device. */
  markSeen(): void {
    this.opened = true;
    if (!this.auth.currentUser()?.featureTourPending) return;
    this.auth.patchCurrentUser({ featureTourPending: false });
    // A failed request only means it opens once more next time.
    this.http.post<void>('/api/v1/ApplicationUser/me/feature-tour/seen', {}).subscribe({ error: () => undefined });
  }

  private openIfLanding(): void {
    if (this.opened) return;
    const path = this.router.url.split(/[?#]/)[0];
    if (!LANDING_PATHS.has(path)) return;
    this.opened = true;
    void this.router.navigateByUrl(DISCOVER_PATH);
  }
}
