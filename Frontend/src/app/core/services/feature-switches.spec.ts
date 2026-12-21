import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { CanActivateFn, Router, UrlTree, provideRouter } from '@angular/router';
import { firstValueFrom, isObservable, Observable } from 'rxjs';
import { describe, it, expect } from 'vitest';
import { AuthService } from '../auth/auth.service';
import { FeatureSwitchService, featureGuard, parseDisabledFeatures } from './feature-switches';

function setup(user: { disabledFeatures?: string[] | null } | null, initialized = true) {
  const auth = { currentUser: signal(user), isInitialized: signal(initialized) };
  TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: AuthService, useValue: auth }] });
  return auth;
}

function runGuard(feature: Parameters<typeof featureGuard>[0]) {
  // The guard reads nothing from the route, so it is called without one.
  const guard = featureGuard(feature) as () => ReturnType<CanActivateFn>;
  const result = TestBed.runInInjectionContext(() => guard());
  expect(isObservable(result)).toBe(true);
  return result as Observable<boolean | UrlTree>;
}

describe('parseDisabledFeatures', () => {
  it('reads known names in any case and skips the rest', () => {
    expect(parseDisabledFeatures(' Quotes, chooser ,,wishlist')).toEqual(['quotes', 'chooser']);
    expect(parseDisabledFeatures('EVENTPOLLS')).toEqual(['eventPolls']);
  });

  it('is empty for an empty or missing value', () => {
    expect(parseDisabledFeatures('')).toEqual([]);
    expect(parseDisabledFeatures(null)).toEqual([]);
    expect(parseDisabledFeatures(undefined)).toEqual([]);
  });
});

describe('FeatureSwitchService', () => {
  it('follows disabledFeatures of the signed-in user', () => {
    const auth = setup({ disabledFeatures: ['quotes'] });
    const service = TestBed.inject(FeatureSwitchService);

    expect(service.isEnabled('quotes')).toBe(false);
    expect(service.isEnabled('events')).toBe(true);

    auth.currentUser.set({ disabledFeatures: null });
    expect(service.disabled()).toEqual([]);
    expect(service.isEnabled('quotes')).toBe(true);
  });

  it('has everything on while signed out', () => {
    setup(null);
    expect(TestBed.inject(FeatureSwitchService).isEnabled('achievements')).toBe(true);
  });
});

describe('featureGuard', () => {
  it('sends a switched-off feature to the home page', async () => {
    setup({ disabledFeatures: ['achievements'] });

    const result = await firstValueFrom(runGuard('achievements'));

    expect(result instanceof UrlTree).toBe(true);
    expect(TestBed.inject(Router).serializeUrl(result as UrlTree)).toBe('/');
  });

  it('lets a feature that is on through', async () => {
    setup({ disabledFeatures: ['achievements'] });
    expect(await firstValueFrom(runGuard('quotes'))).toBe(true);
  });

  it('waits until the user is known', async () => {
    const auth = setup(null, false);
    let result: boolean | UrlTree | undefined;
    runGuard('quotes').subscribe(r => (result = r));
    TestBed.tick();
    expect(result).toBeUndefined();

    auth.currentUser.set({ disabledFeatures: ['quotes'] });
    auth.isInitialized.set(true);
    TestBed.tick();

    expect(result instanceof UrlTree).toBe(true);
  });
});
