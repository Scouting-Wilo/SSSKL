import { Injectable, Injector, computed, inject, signal } from '@angular/core';
import { toObservable } from '@angular/core/rxjs-interop';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Router } from '@angular/router';
import { BehaviorSubject, from, Observable, of, switchMap, throwError, timer } from 'rxjs';
import { catchError, filter, map, retry, take, tap } from 'rxjs/operators';
import { PasskeyDto } from '../models/passkey.model';
import { fileToBase64 } from '../../shared/utils/file-to-base64';
import { TurnstileService } from '../services/turnstile.service';
import { EmbeddedService } from '../services/embedded.service';

export interface AccessTokenResponse {
    tokenType: string | null;
    accessToken: string;
    expiresIn: number;
    refreshToken: string;
}

export interface RefreshRequest {
    refreshToken: string;
}

export interface ApplicationUserDetailedDto {
    id: string;
    userName: string;
    email: string | null;
    emailConfirmed: boolean;
    phoneNumber: string | null;
    phoneNumberConfirmed: boolean;
    name: string | null;
    surname: string | null;
    fullName: string;
    saldo: number;
    lastOrdered: string;
    profilePictureUrl: string | null;
    roles: string[];
    /** An admin who must set up 2FA or a passkey before admin pages work. */
    secondFactorRequired?: boolean | null;
    /** A self-registered account that an admin hasn't approved yet: only the pending page, settings and about. */
    membershipPending?: boolean;
    /** A review account (Reviewer role only): can look around but not order or change anything. */
    readOnly?: boolean;
    /** Not seen "Ontdek SSSKL" since it was last reset: the SPA opens it once by itself (members only). */
    featureTourPending?: boolean | null;
    /** Only on /me: the features admins switched off (see core/services/feature-switches.ts). */
    disabledFeatures?: string[] | null;
}

export interface ApplicationUserSelfUpdateDto {
    phoneNumber?: string | null;
    name?: string | null;
    surname?: string | null;
    description?: string | null;
}

export interface InfoRequest {
    newEmail?: string | null;
    newPassword?: string | null;
    oldPassword?: string | null;
    /** An account without a password confirms a new email address with a code (2FA on) or a passkey. */
    twoFactorCode?: string | null;
    passkeyCredential?: unknown;
}

export interface InfoResponse {
    email: string;
    isEmailConfirmed: boolean;
    /** False for passkey-only accounts, which confirm changes with a passkey instead of a password. */
    hasPassword?: boolean;
}

/**
 * Proof that the account's owner is at the keyboard, for adding a passkey: the password (when the account has one) and,
 * when 2FA is on or there is no password, an authenticator/recovery code or a passkey assertion.
 */
export interface OwnerConfirmation {
    password?: string | null;
    twoFactorCode?: string | null;
    passkeyCredential?: unknown;
}

export interface TwoFactorRequest {
    enable?: boolean | null;
    /**
     * A code from the authenticator app: enables 2FA. Turning 2FA off or resetting its key or recovery codes needs
     * `password` plus this code (or a recovery code) or `passkeyCredential`.
     */
    twoFactorCode?: string | null;
    /** The current password: needed (with a second factor) to turn 2FA off or reset its key or recovery codes. */
    password?: string | null;
    /** A passkey assertion (from `WebAuthnService.confirmWithPasskey`), instead of `twoFactorCode`. */
    passkeyCredential?: unknown;
    resetSharedKey?: boolean;
    resetRecoveryCodes?: boolean;
    forgetMachine?: boolean;
}

export interface TwoFactorResponse {
    sharedKey: string;
    recoveryCodesLeft: number;
    recoveryCodes: string[] | null;
    isTwoFactorEnabled: boolean;
    isMachineRemembered: boolean;
}

// PasskeyDto moved to ../models/passkey.model

const ACCESS_TOKEN_KEY = 'access_token';
const REFRESH_TOKEN_KEY = 'refresh_token';

/**
 * The session lives in one of two places:
 * - In a normal browser: the API's HttpOnly Identity cookie (`usesCookie`). No tokens in storage, so a script
 *   injected into the page can't steal the session. The session is found with GET applicationuser/me.
 * - In the mobile app's WebView (embedded mode): bearer tokens in localStorage/sessionStorage, exactly as
 *   before. The app reads them there after its login sheet and injects them into every page it shows.
 */

@Injectable({
    providedIn: 'root'
})
export class AuthService {
    private http = inject(HttpClient);
    private router = inject(Router);
    private turnstile = inject(TurnstileService);
    private embedded = inject(EmbeddedService);
    private injector = inject(Injector);

    private readonly API_URL = `/api/v1/identity`;
    private readonly USER_API_URL = `/api/v1/ApplicationUser`;

    private currentUserSignal = signal<ApplicationUserDetailedDto | null>(null);
    private isInitializedSignal = signal<boolean>(false);
    public isRefreshing = false;
    public refreshTokenSubject = new BehaviorSubject<string | null>(null);

    /** True in a normal browser, where the session is the API's HttpOnly cookie instead of bearer tokens. */
    readonly usesCookie = !this.embedded.isEmbedded;

    // Public computed signals for components to consume
    currentUser = computed(() => this.currentUserSignal());
    isAuthenticated = computed(() => !!this.currentUserSignal() || (!this.usesCookie && !!this.getAccessToken()));
    isInitialized = computed(() => this.isInitializedSignal());

    constructor() {
        // Defer initAuth to prevent circular dependency with HttpInterceptor
        setTimeout(() => {
            this.initAuth();
        });
    }

    private initAuth(): void {
        if (this.usesCookie) {
            this.initCookieSession();
            return;
        }
        const token = this.getAccessToken();
        if (token) {
            // If we have a token, fetch user info to populate the current user signal
            this.fetchCurrentUser().subscribe({
                next: () => this.isInitializedSignal.set(true),
                error: (err) => {
                    console.error('Failed to fetch user:', err);
                    this.isInitializedSignal.set(true);
                }
            });
        } else {
            this.isInitializedSignal.set(true);
        }
    }

    /**
     * Cookie mode: swaps tokens left in storage by an earlier version (once, then deletes them, so nobody is
     * signed out by the switch to cookies), then asks the API who is signed in (401: nobody).
     */
    private initCookieSession(): void {
        const persistent = localStorage.getItem(REFRESH_TOKEN_KEY);
        const refreshToken = persistent || sessionStorage.getItem(REFRESH_TOKEN_KEY);
        const migrate$: Observable<unknown> = refreshToken
            ? this.http.post(`${this.API_URL}/cookie`, { refreshToken }, { params: this.cookieParams(!!persistent) }).pipe(
                tap(() => this.clearTokens()),
                catchError((err: unknown) => {
                    // A rejected token is useless; after a network error, try again on the next start.
                    if (err instanceof HttpErrorResponse && (err.status === 400 || err.status === 401)) {
                        this.clearTokens();
                    }
                    return of(null);
                })
            )
            : of(null);

        migrate$.pipe(
            switchMap(() => this.fetchCurrentUser().pipe(
                // A network blip or server error at start must not look like being signed out (a kiosk reloads
                // too): retry a few times. A 401 just means nobody is signed in.
                retry({
                    count: 2,
                    delay: (err: unknown, attempt: number) =>
                        err instanceof HttpErrorResponse && err.status !== 401 && err.status !== 403
                            ? timer(attempt * 1000)
                            : throwError(() => err)
                })
            ))
        ).subscribe({
            next: () => this.isInitializedSignal.set(true),
            error: (err: unknown) => {
                if (!(err instanceof HttpErrorResponse && err.status === 401)) {
                    console.error('Failed to fetch user:', err);
                }
                this.isInitializedSignal.set(true);
            }
        });
    }

    /** `useCookies` gives a persistent cookie (180 days, sliding), `useSessionCookies` one that ends with the browser. */
    private cookieParams(persistent: boolean): Record<string, string> {
        return persistent ? { useCookies: 'true' } : { useSessionCookies: 'true' };
    }

    login(credentials: { userName?: string, password?: string, twoFactorCode?: string, twoFactorRecoveryCode?: string }, rememberMe: boolean = false, turnstileToken: string | null = null): Observable<unknown> {
        if (this.usesCookie) {
            // The API sets the HttpOnly cookie; the user is loaded before this emits, so guards see the session.
            return this.http.post(`${this.API_URL}/login`, credentials, {
                headers: this.turnstile.headers(turnstileToken),
                params: this.cookieParams(rememberMe)
            }).pipe(switchMap(() => this.fetchCurrentUser()));
        }
        return this.http.post<AccessTokenResponse>(`${this.API_URL}/login`, credentials, { headers: this.turnstile.headers(turnstileToken) }).pipe(
            tap(response => {
                this.setTokens(response, rememberMe);
            }),
            tap(() => {
                this.fetchCurrentUser().subscribe({
                    error: (err) => console.error('Failed to fetch user:', err)
                });
            })
        );
    }

    register(userData: any, turnstileToken: string | null = null): Observable<any> {
        return this.http.post(`${this.API_URL}/register`, userData, { headers: this.turnstile.headers(turnstileToken) });
    }

    /** True inside the mobile app's WebView, where the native app owns the session. */
    get isEmbedded(): boolean {
        return this.embedded.isEmbedded;
    }

    /**
     * Signs out. Only call this when the user asked for it or the session is really gone (refresh token
     * rejected): in the mobile app it also signs out the whole native app.
     */
    logout(): void {
        if (this.usesCookie) {
            // Clears the HttpOnly cookie, which only the API can do.
            this.http.post(`${this.API_URL}/logout`, null, { params: { useCookies: 'true' } }).subscribe({
                error: (err) => console.error('Logout failed:', err)
            });
        }
        this.clearTokens();
        this.currentUserSignal.set(null);
        // In the mobile app the session is native: signing out here signs out the app.
        this.embedded.notifyNative('logout');
        void this.router.navigate(['/']);
    }

    /** Bearer mode (the mobile app) only; in cookie mode the API renews the cookie itself (sliding expiration). */
    refreshTokens(): Observable<AccessTokenResponse> {
        const refreshToken = this.getRefreshToken();
        if (!refreshToken) {
            return throwError(() => new Error('No refresh token available'));
        }

        return this.http.post<AccessTokenResponse>(`${this.API_URL}/refresh`, { refreshToken }).pipe(
            tap(response => {
                // Determine if we should use localStorage or sessionStorage
                const isPersistent = !!localStorage.getItem('access_token');
                this.setTokens(response, isPersistent);
            })
        );
    }


    private fetchCurrentUser(): Observable<ApplicationUserDetailedDto> {
        return this.http.get<ApplicationUserDetailedDto>(`${this.USER_API_URL}/me`).pipe(
            tap(user => this.currentUserSignal.set(user))
        );
    }

    /** Loads GET /me again, e.g. to see whether a pending account has been approved. */
    reloadCurrentUser(): Observable<ApplicationUserDetailedDto> {
        return this.fetchCurrentUser();
    }

    /** Changes fields of the signed-in user locally, after a request that changed them on the server. */
    patchCurrentUser(patch: Partial<ApplicationUserDetailedDto>): void {
        this.currentUserSignal.update(user => user ? { ...user, ...patch } : user);
    }

    refreshCurrentUser(): void {
        this.fetchCurrentUser().subscribe({
            error: (err) => console.error('Failed to refresh user:', err)
        });
    }

    updateMe(data: ApplicationUserSelfUpdateDto): Observable<any> {
        return this.http.put(`${this.USER_API_URL}/me`, data).pipe(
            tap(() => this.refreshCurrentUser())
        );
    }

    getIdentityInfo(): Observable<InfoResponse> {
        return this.http.get<InfoResponse>(`${this.API_URL}/manage/info`);
    }

    updateIdentityInfo(data: InfoRequest): Observable<InfoResponse> {
        return this.http.post<InfoResponse>(`${this.API_URL}/manage/info`, data);
    }

    manage2fa(data: TwoFactorRequest): Observable<TwoFactorResponse> {
        // Turning 2FA on or off changes whether an admin may use the admin pages (secondFactorRequired).
        return this.http.post<TwoFactorResponse>(`${this.API_URL}/manage/2fa`, data).pipe(
            tap(() => this.refreshCurrentUser())
        );
    }

    downloadPersonalData(): Observable<Blob> {
        return this.http.post(`${this.USER_API_URL}/me/personaldata`, {}, { responseType: 'blob' });
    }

    deleteAccount(): Observable<any> {
        return this.http.delete(`${this.USER_API_URL}/me`);
    }

    uploadProfilePicture(projectId: string, file: File): Observable<any> {
        const fileName = file.name || 'profile-picture';
        const contentType = file.type || 'application/octet-stream';

        return from(fileToBase64(file)).pipe(
            switchMap(base64Content =>
                this.http.post(`${this.USER_API_URL}/me/profile-picture`, {
                    fileName,
                    contentType,
                    base64Content
                })
            ),
            tap(() => this.refreshCurrentUser())
        );
    }

    deleteProfilePicture(): Observable<any> {
        return this.http.delete(`${this.USER_API_URL}/me/profile-picture`).pipe(
            tap(() => this.refreshCurrentUser())
        );
    }

    /** Without a user name the options allow any of the user's passkeys for this site (discoverable credentials). */
    getPasskeyRequestOptions(userName?: string): Observable<any> {
        const params: Record<string, string> = userName ? { userName } : {};
        return this.http.get(`${this.API_URL}/PasskeyRequestOptions`, { params });
    }

    loginWithPasskey(assertion: any): Observable<unknown> {
        if (this.usesCookie) {
            return this.http.post(`${this.API_URL}/PasskeyAssertion`, assertion, { params: this.cookieParams(true) }).pipe(
                switchMap(() => this.fetchCurrentUser())
            );
        }
        return this.http.post<AccessTokenResponse>(`${this.API_URL}/PasskeyAssertion`, assertion).pipe(
            tap(response => this.setTokens(response, true)),
            tap(() => this.fetchCurrentUser().subscribe())
        );
    }

    /** The options for a new passkey; the API only gives them after the owner confirms (see OwnerConfirmation). */
    getPasskeyCreationOptions(confirmation: OwnerConfirmation): Observable<any> {
        return this.http.post(`${this.API_URL}/PasskeyCreationOptions`, confirmation);
    }

    registerPasskey(credential: any, name?: string): Observable<any> {
        return this.http.post(`${this.API_URL}/PasskeyCreation`, { credential, name }).pipe(
            tap(() => this.refreshCurrentUser())
        );
    }

    getPasskeys(): Observable<PasskeyDto[]> {
        return this.http.get<PasskeyDto[]>(`${this.API_URL}/manage/Passkeys`);
    }

    deletePasskey(credentialIdBase64: string): Observable<any> {
        return this.http.post(`${this.API_URL}/manage/DeletePasskey`, { credentialIdBase64 }).pipe(
            tap(() => this.refreshCurrentUser())
        );
    }

    /** The bearer token of the mobile app's session; always null in cookie mode. */
    getAccessToken(): string | null {
        if (this.usesCookie) {
            return null;
        }
        return localStorage.getItem(ACCESS_TOKEN_KEY) || sessionStorage.getItem(ACCESS_TOKEN_KEY);
    }

    getRefreshToken(): string | null {
        if (this.usesCookie) {
            return null;
        }
        return localStorage.getItem(REFRESH_TOKEN_KEY) || sessionStorage.getItem(REFRESH_TOKEN_KEY);
    }

    /**
     * Resolves once the session is known (after the start-up check), with whether someone is signed in.
     * In bearer mode a stored token counts right away, as before.
     */
    whenSessionKnown(): Observable<boolean> {
        if (!this.usesCookie) {
            return of(!!this.getAccessToken());
        }
        return toObservable(this.isInitializedSignal, { injector: this.injector }).pipe(
            filter(initialized => initialized),
            take(1),
            map(() => !!this.currentUserSignal())
        );
    }

    /** Cookie mode: the API answered 401 while we thought someone was signed in (cookie expired or revoked). */
    get hasCookieSession(): boolean {
        return this.usesCookie && !!this.currentUserSignal();
    }

    // Embedded mode only: the mobile app reads these keys after its login sheet (WebSessionScript.ReadTokensScript).
    private setTokens(response: AccessTokenResponse, rememberMe: boolean): void {
        const storage = rememberMe ? localStorage : sessionStorage;
        storage.setItem(ACCESS_TOKEN_KEY, response.accessToken);
        storage.setItem(REFRESH_TOKEN_KEY, response.refreshToken);
    }

    private clearTokens(): void {
        localStorage.removeItem(ACCESS_TOKEN_KEY);
        localStorage.removeItem(REFRESH_TOKEN_KEY);
        sessionStorage.removeItem(ACCESS_TOKEN_KEY);
        sessionStorage.removeItem(REFRESH_TOKEN_KEY);
    }
}
