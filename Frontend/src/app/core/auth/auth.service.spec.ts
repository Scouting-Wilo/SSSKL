import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router } from '@angular/router';
import { describe, it, expect, afterEach, vi } from 'vitest';
import { firstValueFrom } from 'rxjs';
import { AuthService } from './auth.service';
import { EmbeddedService } from '../services/embedded.service';

describe('AuthService', () => {
  function setup(embedded: boolean) {
    const embeddedService = { isEmbedded: embedded, notifyNative: vi.fn() };
    const router = { navigate: vi.fn(() => Promise.resolve(true)) };
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: EmbeddedService, useValue: embeddedService },
        { provide: Router, useValue: router },
      ],
    });
    return { service: TestBed.inject(AuthService), embeddedService, router };
  }

  afterEach(() => {
    localStorage.clear();
    sessionStorage.clear();
  });

  it('exposes whether it runs inside the mobile app', () => {
    expect(setup(true).service.isEmbedded).toBe(true);
  });

  it('logout clears the tokens, notifies the app and navigates home', () => {
    localStorage.setItem('access_token', 'a');
    localStorage.setItem('refresh_token', 'r');
    sessionStorage.setItem('access_token', 'a');
    const { service, embeddedService, router } = setup(true);

    service.logout();

    expect(service.getAccessToken()).toBeNull();
    expect(service.getRefreshToken()).toBeNull();
    expect(embeddedService.notifyNative).toHaveBeenCalledWith('logout');
    expect(router.navigate).toHaveBeenCalledWith(['/']);
  });

  it('asks for passkey options for any passkey when there is no user name', () => {
    const { service } = setup(false);
    const http = TestBed.inject(HttpTestingController);

    service.getPasskeyRequestOptions().subscribe();

    const req = http.expectOne(r => r.url === '/api/v1/identity/PasskeyRequestOptions');
    expect(req.request.params.has('userName')).toBe(false);
    req.flush({});
  });

  it('asks for passkey options of one user when given a user name', () => {
    const { service } = setup(false);
    const http = TestBed.inject(HttpTestingController);

    service.getPasskeyRequestOptions('kim').subscribe();

    const req = http.expectOne(r => r.url === '/api/v1/identity/PasskeyRequestOptions');
    expect(req.request.params.get('userName')).toBe('kim');
    req.flush({});
  });

  describe('in a normal browser (cookie session)', () => {
    const user = { id: 'u1', userName: 'kim', roles: ['User'] };
    const tick = () => new Promise(resolve => setTimeout(resolve));

    async function started(): Promise<{ service: AuthService; http: HttpTestingController; router: { navigate: ReturnType<typeof vi.fn> } }> {
      const { service, router } = setup(false);
      const http = TestBed.inject(HttpTestingController);
      await tick(); // initAuth runs after a timeout
      return { service, http, router };
    }

    it('finds the session with GET me and keeps no tokens', async () => {
      const { service, http } = await started();

      http.expectOne('/api/v1/ApplicationUser/me').flush(user);

      expect(service.usesCookie).toBe(true);
      expect(service.isInitialized()).toBe(true);
      expect(service.isAuthenticated()).toBe(true);
      expect(service.getAccessToken()).toBeNull();
      expect(await firstValueFrom(service.whenSessionKnown())).toBe(true);
      http.verify();
    });

    it('is signed out when GET me answers 401', async () => {
      const { service, http, router } = await started();

      http.expectOne('/api/v1/ApplicationUser/me').flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(service.isInitialized()).toBe(true);
      expect(service.isAuthenticated()).toBe(false);
      expect(await firstValueFrom(service.whenSessionKnown())).toBe(false);
      expect(router.navigate).not.toHaveBeenCalled();
      http.verify();
    });

    it('ignores leftover tokens for requests (they are not a session)', async () => {
      localStorage.setItem('access_token', 'a');
      const { service, http } = await started();

      expect(service.getAccessToken()).toBeNull();
      expect(service.isAuthenticated()).toBe(false);
      http.expectOne('/api/v1/ApplicationUser/me').flush(null, { status: 401, statusText: 'Unauthorized' });
    });

    it('swaps a stored refresh token for a persistent cookie once, then deletes the tokens', async () => {
      localStorage.setItem('access_token', 'a');
      localStorage.setItem('refresh_token', 'r');
      const { service, http } = await started();

      const swap = http.expectOne(r => r.url === '/api/v1/identity/cookie');
      expect(swap.request.method).toBe('POST');
      expect(swap.request.body).toEqual({ refreshToken: 'r' });
      expect(swap.request.params.get('useCookies')).toBe('true');
      swap.flush(null);
      http.expectOne('/api/v1/ApplicationUser/me').flush(user);

      expect(localStorage.getItem('access_token')).toBeNull();
      expect(localStorage.getItem('refresh_token')).toBeNull();
      expect(service.isAuthenticated()).toBe(true);
      http.verify();
    });

    it('swaps a sessionStorage token for a session cookie', async () => {
      sessionStorage.setItem('refresh_token', 'r');
      const { http } = await started();

      const swap = http.expectOne(r => r.url === '/api/v1/identity/cookie');
      expect(swap.request.params.get('useSessionCookies')).toBe('true');
      swap.flush(null);
      http.expectOne('/api/v1/ApplicationUser/me').flush(user);
      expect(sessionStorage.getItem('refresh_token')).toBeNull();
    });

    it('drops a rejected refresh token and continues signed out', async () => {
      localStorage.setItem('refresh_token', 'r');
      const { service, http } = await started();

      http.expectOne(r => r.url === '/api/v1/identity/cookie').flush(null, { status: 401, statusText: 'Unauthorized' });
      http.expectOne('/api/v1/ApplicationUser/me').flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(localStorage.getItem('refresh_token')).toBeNull();
      expect(service.isAuthenticated()).toBe(false);
    });

    it('keeps the refresh token for the next start when the swap fails offline', async () => {
      localStorage.setItem('refresh_token', 'r');
      const { http } = await started();

      http.expectOne(r => r.url === '/api/v1/identity/cookie').error(new ProgressEvent('error'));
      http.expectOne('/api/v1/ApplicationUser/me').flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(localStorage.getItem('refresh_token')).toBe('r');
    });

    it('logs in with a persistent cookie when "remember me" is on, and loads the user before emitting', async () => {
      const { service, http } = await started();
      http.expectOne('/api/v1/ApplicationUser/me').flush(null, { status: 401, statusText: 'Unauthorized' });
      const next = vi.fn();

      service.login({ userName: 'kim', password: 'pw' }, true).subscribe(next);
      const login = http.expectOne(r => r.url === '/api/v1/identity/login');
      expect(login.request.params.get('useCookies')).toBe('true');
      login.flush(null);
      expect(next).not.toHaveBeenCalled();
      http.expectOne('/api/v1/ApplicationUser/me').flush(user);

      expect(next).toHaveBeenCalled();
      expect(service.isAuthenticated()).toBe(true);
      expect(localStorage.getItem('access_token')).toBeNull();
      expect(sessionStorage.getItem('access_token')).toBeNull();
    });

    it('logs in with a session cookie without "remember me"', async () => {
      const { service, http } = await started();
      http.expectOne('/api/v1/ApplicationUser/me').flush(null, { status: 401, statusText: 'Unauthorized' });

      service.login({ userName: 'kim', password: 'pw' }, false).subscribe();

      expect(http.expectOne(r => r.url === '/api/v1/identity/login').request.params.get('useSessionCookies')).toBe('true');
    });

    it('signs in with a passkey on a persistent cookie', async () => {
      const { service, http } = await started();
      http.expectOne('/api/v1/ApplicationUser/me').flush(null, { status: 401, statusText: 'Unauthorized' });

      service.loginWithPasskey({ id: 'x' }).subscribe();
      const assertion = http.expectOne(r => r.url === '/api/v1/identity/PasskeyAssertion');
      expect(assertion.request.params.get('useCookies')).toBe('true');
      assertion.flush(null);
      http.expectOne('/api/v1/ApplicationUser/me').flush(user);

      expect(service.isAuthenticated()).toBe(true);
      expect(localStorage.getItem('access_token')).toBeNull();
    });

    it('logout asks the API to clear the cookie', async () => {
      const { service, http, router } = await started();
      http.expectOne('/api/v1/ApplicationUser/me').flush(user);

      service.logout();

      const logout = http.expectOne(r => r.url === '/api/v1/identity/logout');
      expect(logout.request.params.get('useCookies')).toBe('true');
      logout.flush(null);
      expect(service.isAuthenticated()).toBe(false);
      expect(router.navigate).toHaveBeenCalledWith(['/']);
    });
  });

  describe('in the mobile app (bearer tokens)', () => {
    it('keeps writing the tokens to localStorage, where the app reads them after its login sheet', () => {
      const { service } = setup(true);
      const http = TestBed.inject(HttpTestingController);

      service.login({ userName: 'kim', password: 'pw' }, true).subscribe();
      const login = http.expectOne('/api/v1/identity/login');
      expect(login.request.params.keys()).toEqual([]);
      login.flush({ tokenType: 'Bearer', accessToken: 'a', expiresIn: 3600, refreshToken: 'r' });

      expect(localStorage.getItem('access_token')).toBe('a');
      expect(localStorage.getItem('refresh_token')).toBe('r');
      expect(service.usesCookie).toBe(false);
      expect(service.getAccessToken()).toBe('a');
    });

    it('logout posts nothing to the API (the app owns the session)', () => {
      localStorage.setItem('access_token', 'a');
      const { service } = setup(true);
      const http = TestBed.inject(HttpTestingController);

      service.logout();

      http.expectNone(r => r.url === '/api/v1/identity/logout');
    });
  });
});
