import { inject } from '@angular/core';
import { Router, type CanActivateFn } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from './auth.service';

export const unauthGuard: CanActivateFn = (route, state) => {
  const authService = inject(AuthService);
  const router = inject(Router);

  return authService.whenSessionKnown().pipe(
    map(signedIn => (signedIn || authService.isAuthenticated() ? router.parseUrl('/pos') : true))
  );
};
