import { HttpInterceptorFn, HttpRequest, HttpHandlerFn, HttpEvent, HttpErrorResponse, HttpXsrfTokenExtractor } from '@angular/common/http';
import { inject } from '@angular/core';
import { AuthService } from './auth.service';
import { Observable, throwError } from 'rxjs';
import { catchError, filter, switchMap, take } from 'rxjs/operators';

/** ProblemDetails code of the API's 400 for a cookie request without a valid X-XSRF-TOKEN (AntiforgeryRegistrations). */
export const ANTIFORGERY_FAILED_CODE = 'antiforgery_failed';
const XSRF_HEADER = 'X-XSRF-TOKEN';

export const authInterceptor: HttpInterceptorFn = (req: HttpRequest<any>, next: HttpHandlerFn): Observable<HttpEvent<any>> => {
    const authService = inject(AuthService);
    if (authService.usesCookie) {
        return cookieRequest(req, next, authService, inject(HttpXsrfTokenExtractor));
    }

    const token = authService.getAccessToken();
    const isPublicIdentityEndpoint = req.url.includes('/api/v1/identity/') && !req.url.includes('/manage/') && !req.url.includes('/PasskeyCreation');

    let authReq = req;
    // Don't add token to public identity endpoints.
    if (token && !isPublicIdentityEndpoint) {
        authReq = addTokenHeader(req, token);
    }

    return next(authReq).pipe(
        catchError(error => {
            if (error instanceof HttpErrorResponse && error.status === 401 && !isPublicIdentityEndpoint) {
                return handle401Error(authReq, next, authService);
            }
            return throwError(() => error);
        })
    );
};

/**
 * Normal browser: the HttpOnly cookie carries the session (Angular's XSRF support adds X-XSRF-TOKEN).
 * - A 400 for a stale XSRF token (e.g. the user signed in again in another tab) is retried once with the fresh
 *   token the rejection set.
 * - A 401 while someone was signed in means the cookie expired or was revoked (sign out everywhere, password
 *   change): sign out locally. There is no refresh token to try.
 */
function cookieRequest(req: HttpRequest<any>, next: HttpHandlerFn, authService: AuthService, xsrf: HttpXsrfTokenExtractor): Observable<HttpEvent<any>> {
    const isIdentityEndpoint = req.url.includes('/api/v1/identity/') && !req.url.includes('/manage/');
    // Only matters for a cross-origin API URL (environment.apiUrl); same-origin requests send cookies anyway.
    const cookieReq = req.url.includes('/api/') || req.url.includes('/hubs/') ? req.clone({ withCredentials: true }) : req;

    return next(cookieReq).pipe(
        catchError(error => {
            if (error instanceof HttpErrorResponse) {
                if (error.status === 400 && error.error?.code === ANTIFORGERY_FAILED_CODE) {
                    const token = xsrf.getToken();
                    if (token) {
                        return next(cookieReq.clone({ setHeaders: { [XSRF_HEADER]: token } }));
                    }
                }
                if (error.status === 401 && !isIdentityEndpoint && authService.hasCookieSession) {
                    authService.logout();
                }
            }
            return throwError(() => error);
        })
    );
}

function handle401Error(request: HttpRequest<any>, next: HttpHandlerFn, authService: AuthService) {
    if (!authService.isRefreshing) {
        authService.isRefreshing = true;
        authService.refreshTokenSubject.next(null);

        return authService.refreshTokens().pipe(
            // Only the refresh itself decides about the session; errors of the retried request just propagate.
            catchError((err) => {
                authService.isRefreshing = false;
                // In the mobile app the native app owns the session (and re-injects tokens), so a network blip
                // or server error during refresh must not sign out the whole app: only a rejected refresh does.
                if (isSessionRejected(err) || !authService.isEmbedded) {
                    authService.logout();
                }
                return throwError(() => err);
            }),
            switchMap((tokenResponse) => {
                authService.isRefreshing = false;
                authService.refreshTokenSubject.next(tokenResponse.accessToken);
                return next(addTokenHeader(request, tokenResponse.accessToken));
            })
        );
    } else {
        return authService.refreshTokenSubject.pipe(
            filter(token => token !== null),
            take(1),
            switchMap((token) => next(addTokenHeader(request, token!)))
        );
    }
}

/** The refresh token is missing or the server rejected it (400/401): the session is really over. */
function isSessionRejected(err: unknown): boolean {
    if (!(err instanceof HttpErrorResponse)) {
        return true; // no refresh token available
    }
    return err.status === 400 || err.status === 401;
}

function addTokenHeader(request: HttpRequest<any>, token: string) {
    return request.clone({
        setHeaders: {
            Authorization: `Bearer ${token}`
        }
    });
}
