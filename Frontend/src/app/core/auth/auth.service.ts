import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { BehaviorSubject, from, Observable, switchMap, throwError } from 'rxjs';
import { tap } from 'rxjs/operators';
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
}

export interface InfoResponse {
    email: string;
    isEmailConfirmed: boolean;
}

export interface TwoFactorRequest {
    enable?: boolean | null;
    twoFactorCode?: string | null;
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

@Injectable({
    providedIn: 'root'
})
export class AuthService {
    private http = inject(HttpClient);
    private router = inject(Router);
    private turnstile = inject(TurnstileService);
    private embedded = inject(EmbeddedService);

    private readonly API_URL = `/api/v1/identity`;
    private readonly USER_API_URL = `/api/v1/ApplicationUser`;

    private currentUserSignal = signal<ApplicationUserDetailedDto | null>(null);
    private isInitializedSignal = signal<boolean>(false);
    public isRefreshing = false;
    public refreshTokenSubject = new BehaviorSubject<string | null>(null);

    // Public computed signals for components to consume
    currentUser = computed(() => this.currentUserSignal());
    isAuthenticated = computed(() => !!this.currentUserSignal() || !!this.getAccessToken());
    isInitialized = computed(() => this.isInitializedSignal());

    constructor() {
        // Defer initAuth to prevent circular dependency with HttpInterceptor
        setTimeout(() => {
            this.initAuth();
        });
    }

    private initAuth(): void {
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

    login(credentials: { userName?: string, password?: string, twoFactorCode?: string, twoFactorRecoveryCode?: string }, rememberMe: boolean = false, turnstileToken: string | null = null): Observable<AccessTokenResponse> {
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
        this.clearTokens();
        this.currentUserSignal.set(null);
        // In the mobile app the session is native: signing out here signs out the app.
        this.embedded.notifyNative('logout');
        void this.router.navigate(['/']);
    }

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

    loginWithPasskey(assertion: any): Observable<AccessTokenResponse> {
        return this.http.post<AccessTokenResponse>(`${this.API_URL}/PasskeyAssertion`, assertion).pipe(
            tap(response => this.setTokens(response, true)),
            tap(() => this.fetchCurrentUser().subscribe())
        );
    }

    getPasskeyCreationOptions(): Observable<any> {
        return this.http.get(`${this.API_URL}/PasskeyCreationOptions`);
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

    getAccessToken(): string | null {
        return localStorage.getItem('access_token') || sessionStorage.getItem('access_token');
    }

    getRefreshToken(): string | null {
        return localStorage.getItem('refresh_token') || sessionStorage.getItem('refresh_token');
    }

    private setTokens(response: AccessTokenResponse, rememberMe: boolean): void {
        const storage = rememberMe ? localStorage : sessionStorage;
        storage.setItem('access_token', response.accessToken);
        storage.setItem('refresh_token', response.refreshToken);
    }

    private clearTokens(): void {
        localStorage.removeItem('access_token');
        localStorage.removeItem('refresh_token');
        sessionStorage.removeItem('access_token');
        sessionStorage.removeItem('refresh_token');
    }
}
