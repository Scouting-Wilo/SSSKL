import { TestBed } from '@angular/core/testing';
import { Component, signal } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthService } from '../../core/auth/auth.service';
import { EmbeddedService } from '../../core/services/embedded.service';
import { FEATURE_TOUR_DELAY_MS, FeatureTourService } from './feature-tour.service';

@Component({ template: '' })
class BlankComponent {}

type User = { id: string; roles: string[]; featureTourPending?: boolean | null };

describe('FeatureTourService', () => {
  let currentUser: ReturnType<typeof signal<User | null>>;
  let auth: { currentUser: typeof currentUser; patchCurrentUser: ReturnType<typeof vi.fn> };
  let router: Router;
  let http: HttpTestingController;

  function setup(embedded = false) {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: '', component: BlankComponent },
          { path: 'pos', component: BlankComponent },
          { path: 'events/:id', component: BlankComponent },
          { path: 'discover', component: BlankComponent },
        ]),
        { provide: AuthService, useValue: auth },
        { provide: EmbeddedService, useValue: { isEmbedded: embedded } },
      ],
    });
    router = TestBed.inject(Router);
    http = TestBed.inject(HttpTestingController);
    const service = TestBed.inject(FeatureTourService);
    TestBed.runInInjectionContext(() => service.start());
    return service;
  }

  async function settle(url: string) {
    await router.navigateByUrl(url);
    TestBed.tick();
    await new Promise(r => setTimeout(r, FEATURE_TOUR_DELAY_MS + 20));
  }

  beforeEach(() => {
    currentUser = signal<User | null>({ id: 'me', roles: ['User'], featureTourPending: true });
    auth = {
      currentUser,
      patchCurrentUser: vi.fn((patch: Partial<User>) => currentUser.update(u => (u ? { ...u, ...patch } : u))),
    };
  });

  it('opens the page once for a member landing on the POS', async () => {
    setup();
    const navigate = vi.spyOn(router, 'navigateByUrl');

    await settle('/pos');

    expect(navigate).toHaveBeenLastCalledWith('/discover');
  });

  it('leaves deep links alone', async () => {
    setup();
    const navigate = vi.spyOn(router, 'navigateByUrl');

    await settle('/events/42');

    expect(navigate).not.toHaveBeenCalledWith('/discover');
  });

  it('does nothing when already seen, for kiosks, guests or in the app', async () => {
    for (const [user, embedded] of [
      [{ id: 'a', roles: ['User'], featureTourPending: false }, false],
      [{ id: 'b', roles: ['User', 'Kiosk'], featureTourPending: true }, false],
      [{ id: 'c', roles: ['Guest'], featureTourPending: true }, false],
      [{ id: 'd', roles: ['User'], featureTourPending: true }, true],
    ] as [User, boolean][]) {
      TestBed.resetTestingModule();
      currentUser.set(user);
      setup(embedded);
      const navigate = vi.spyOn(router, 'navigateByUrl');

      await settle('/pos');

      expect(navigate).not.toHaveBeenCalledWith('/discover');
    }
  }, 10_000);

  it('marks the page seen once and updates the user locally', () => {
    const service = setup();

    service.markSeen();
    service.markSeen();

    http.expectOne('/api/v1/ApplicationUser/me/feature-tour/seen').flush(null);
    http.verify();
    expect(currentUser()?.featureTourPending).toBe(false);
  });
});
