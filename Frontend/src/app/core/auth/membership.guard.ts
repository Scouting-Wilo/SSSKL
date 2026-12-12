import { inject } from '@angular/core';
import { toObservable } from '@angular/core/rxjs-interop';
import { CanActivateChildFn, CanActivateFn, Router } from '@angular/router';
import { filter, map, take } from 'rxjs';
import { AuthService } from './auth.service';

/** Pages an account that waits for approval may open (the API refuses it everything else). */
export const PENDING_ALLOWED_PATHS = ['/pending', '/settings', '/about'];

function isAllowedWhilePending(url: string): boolean {
  const path = url.split(/[?#]/)[0];
  return PENDING_ALLOWED_PATHS.some((allowed) => path === allowed || path.startsWith(allowed + '/'));
}

/**
 * Keeps accounts that wait for approval (`membershipPending` from GET /me) on the pending page, settings and
 * about. Waits for the current user, so a reload on another page lands on /pending too.
 */
export const membershipGuard: CanActivateChildFn = (_route, state) => {
  const authService = inject(AuthService);
  const router = inject(Router);

  if (!authService.getAccessToken()) {
    return true;
  }

  return toObservable(authService.isInitialized).pipe(
    filter((initialized) => initialized),
    take(1),
    map(() => {
      const pending = authService.currentUser()?.membershipPending === true;
      if (!pending || isAllowedWhilePending(state.url)) {
        return true;
      }
      return router.createUrlTree(['/pending']);
    }),
  );
};

/** The pending page itself: approved members go on to the POS. */
export const pendingPageGuard: CanActivateFn = () => {
  const authService = inject(AuthService);
  const router = inject(Router);

  return toObservable(authService.isInitialized).pipe(
    filter((initialized) => initialized),
    take(1),
    map(() => (authService.currentUser()?.membershipPending === true ? true : router.createUrlTree(['/pos']))),
  );
};
