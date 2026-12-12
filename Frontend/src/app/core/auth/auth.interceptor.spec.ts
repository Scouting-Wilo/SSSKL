import { TestBed } from '@angular/core/testing';
import { HttpClient, HttpErrorResponse, HttpXsrfTokenExtractor, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { BehaviorSubject, Subject, throwError } from 'rxjs';
import { describe, it, expect, afterEach, vi } from 'vitest';
import { ANTIFORGERY_FAILED_CODE, authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';

describe('authInterceptor', () => {
  let httpTestingController: HttpTestingController;

  function setup(embedded: boolean) {
    const refresh$ = new Subject<{ accessToken: string; refreshToken: string }>();
    const authService = {
      isEmbedded: embedded,
      isRefreshing: false,
      refreshTokenSubject: new BehaviorSubject<string | null>(null),
      getAccessToken: vi.fn(() => 'old-token'),
      refreshTokens: vi.fn(() => refresh$.asObservable()),
      logout: vi.fn(),
    };
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: authService },
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    httpTestingController = TestBed.inject(HttpTestingController);
    const http = TestBed.inject(HttpClient);
    const error = vi.fn();
    http.get('/api/v1/products').subscribe({ error });
    httpTestingController.expectOne('/api/v1/products').flush(null, { status: 401, statusText: 'Unauthorized' });
    return { authService, refresh$, error };
  }

  const httpError = (status: number) => new HttpErrorResponse({ status, url: '/api/v1/identity/refresh' });

  afterEach(() => httpTestingController.verify());

  it('retries the request with the renewed token', () => {
    const { authService, refresh$ } = setup(false);

    refresh$.next({ accessToken: 'new-token', refreshToken: 'r' });

    const retry = httpTestingController.expectOne('/api/v1/products');
    expect(retry.request.headers.get('Authorization')).toBe('Bearer new-token');
    retry.flush([]);
    expect(authService.logout).not.toHaveBeenCalled();
  });

  it('logs out when the refresh token is rejected', () => {
    const { authService, refresh$, error } = setup(true);

    refresh$.error(httpError(401));

    expect(authService.logout).toHaveBeenCalledTimes(1);
    expect(error).toHaveBeenCalled();
  });

  it('logs out on a 400 from refresh', () => {
    const { authService, refresh$ } = setup(true);

    refresh$.error(httpError(400));

    expect(authService.logout).toHaveBeenCalledTimes(1);
  });

  it('logs out when there is no refresh token', () => {
    const { authService } = setup(true);
    // The first request already started a refresh; simulate a missing token on a fresh refresh.
    authService.isRefreshing = false;
    authService.refreshTokens.mockReturnValueOnce(throwError(() => new Error('No refresh token available')));

    TestBed.inject(HttpClient).get('/api/v1/other').subscribe({ error: () => undefined });
    httpTestingController.expectOne('/api/v1/other').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(authService.logout).toHaveBeenCalledTimes(1);
  });

  it('does not sign out the mobile app when the refresh fails for a non-auth reason', () => {
    const { authService, refresh$, error } = setup(true);

    refresh$.error(httpError(0));

    expect(authService.logout).not.toHaveBeenCalled();
    expect(error).toHaveBeenCalled();
  });

  it('does not sign out the mobile app on a server error during refresh', () => {
    const { authService, refresh$ } = setup(true);

    refresh$.error(httpError(503));

    expect(authService.logout).not.toHaveBeenCalled();
  });

  it('still logs out in a normal browser when the refresh fails', () => {
    const { authService, refresh$ } = setup(false);

    refresh$.error(httpError(503));

    expect(authService.logout).toHaveBeenCalledTimes(1);
  });

  it('does not log out when the retried request fails', () => {
    const { authService, refresh$, error } = setup(true);

    refresh$.next({ accessToken: 'new-token', refreshToken: 'r' });
    httpTestingController.expectOne('/api/v1/products').flush(null, { status: 500, statusText: 'Server Error' });

    expect(authService.logout).not.toHaveBeenCalled();
    expect(error).toHaveBeenCalled();
  });

});

describe('authInterceptor in a normal browser (cookie session)', () => {
  let httpTestingController: HttpTestingController;

  function setup(hasCookieSession = true) {
    const authService = {
      usesCookie: true,
      hasCookieSession,
      getAccessToken: vi.fn(() => null),
      refreshTokens: vi.fn(),
      logout: vi.fn(),
    };
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: authService },
        { provide: HttpXsrfTokenExtractor, useValue: { getToken: () => 'fresh-token' } },
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    httpTestingController = TestBed.inject(HttpTestingController);
    return { authService, http: TestBed.inject(HttpClient) };
  }

  afterEach(() => httpTestingController.verify());

  it('sends no bearer header and includes credentials', () => {
    const { http } = setup();

    http.get('/api/v1/products').subscribe();

    const req = httpTestingController.expectOne('/api/v1/products');
    expect(req.request.headers.has('Authorization')).toBe(false);
    expect(req.request.withCredentials).toBe(true);
    req.flush([]);
  });

  it('signs out locally when the cookie session is gone', () => {
    const { authService, http } = setup(true);
    const error = vi.fn();

    http.get('/api/v1/products').subscribe({ error });
    httpTestingController.expectOne('/api/v1/products').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(authService.logout).toHaveBeenCalledTimes(1);
    expect(authService.refreshTokens).not.toHaveBeenCalled();
    expect(error).toHaveBeenCalled();
  });

  it('does not sign out on a 401 when nobody was signed in (the start-up check)', () => {
    const { authService, http } = setup(false);

    http.get('/api/v1/ApplicationUser/me').subscribe({ error: () => undefined });
    httpTestingController.expectOne('/api/v1/ApplicationUser/me').flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(authService.logout).not.toHaveBeenCalled();
  });

  it('retries once with the fresh XSRF token after an antiforgery rejection', () => {
    const { http } = setup();
    const next = vi.fn();

    http.post('/api/v1/order', {}).subscribe({ next, error: () => undefined });
    httpTestingController.expectOne('/api/v1/order')
      .flush({ code: ANTIFORGERY_FAILED_CODE }, { status: 400, statusText: 'Bad Request' });

    const retry = httpTestingController.expectOne('/api/v1/order');
    expect(retry.request.headers.get('X-XSRF-TOKEN')).toBe('fresh-token');
    retry.flush({ code: ANTIFORGERY_FAILED_CODE }, { status: 400, statusText: 'Bad Request' });
    // Only once: a second rejection is the caller's.
    httpTestingController.expectNone('/api/v1/order');
  });

  it('passes other 400s through without retrying', () => {
    const { http } = setup();
    const error = vi.fn();

    http.post('/api/v1/order', {}).subscribe({ error });
    httpTestingController.expectOne('/api/v1/order').flush({ title: 'invalid' }, { status: 400, statusText: 'Bad Request' });

    expect(error).toHaveBeenCalled();
  });
});
