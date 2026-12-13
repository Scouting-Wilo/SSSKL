import { inject } from '@angular/core';
import { Router, CanActivateFn } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from './auth.service';

/** Signed-in users only. In a normal browser it waits for the start-up session check (cookie). */
export const authGuard: CanActivateFn = (route, state) => {
    const authService = inject(AuthService);
    const router = inject(Router);

    return authService.whenSessionKnown().pipe(
        map(signedIn => signedIn || router.createUrlTree(['/login'], { queryParams: { returnUrl: state.url } }))
    );
};
