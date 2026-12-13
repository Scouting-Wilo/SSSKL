import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { Router, UrlTree } from '@angular/router';
import { firstValueFrom, isObservable, Observable } from 'rxjs';
import { vi } from 'vitest';
import { membershipGuard, pendingPageGuard } from './membership.guard';
import { AuthService } from './auth.service';

describe('membershipGuard', () => {
  const tree = {} as UrlTree;
  let createUrlTree: ReturnType<typeof vi.fn>;

  function setup(user: { membershipPending?: boolean } | null, token: string | null = 'token') {
    createUrlTree = vi.fn(() => tree);
    TestBed.configureTestingModule({
      providers: [
        { provide: Router, useValue: { createUrlTree } },
        {
          provide: AuthService,
          useValue: { isInitialized: signal(true), currentUser: signal(user), getAccessToken: () => token },
        },
      ],
    });
  }

  async function run(url: string): Promise<boolean | UrlTree> {
    const result = TestBed.runInInjectionContext(() => membershipGuard({} as any, { url } as any));
    return isObservable(result) ? firstValueFrom(result as Observable<boolean | UrlTree>) : (result as boolean);
  }

  it('sends a pending account to the pending page', async () => {
    setup({ membershipPending: true });
    await expect(run('/users')).resolves.toBe(tree);
    expect(createUrlTree).toHaveBeenCalledWith(['/pending']);
  });

  it.each(['/pending', '/settings', '/settings?tab=security', '/about'])('lets a pending account open %s', async (url) => {
    setup({ membershipPending: true });
    await expect(run(url)).resolves.toBe(true);
  });

  it('leaves members alone', async () => {
    setup({ membershipPending: false });
    await expect(run('/users')).resolves.toBe(true);
  });

  it('leaves signed-out visitors to the other guards', async () => {
    setup(null, null);
    await expect(run('/leaderboard')).resolves.toBe(true);
  });
});

describe('pendingPageGuard', () => {
  const tree = {} as UrlTree;

  function run(user: { membershipPending?: boolean } | null): Promise<boolean | UrlTree> {
    TestBed.configureTestingModule({
      providers: [
        { provide: Router, useValue: { createUrlTree: vi.fn(() => tree) } },
        { provide: AuthService, useValue: { isInitialized: signal(true), currentUser: signal(user) } },
      ],
    });
    // The guard ignores the route and state it is called with.
    const guard = pendingPageGuard as unknown as () => Observable<boolean | UrlTree>;
    return firstValueFrom(TestBed.runInInjectionContext(guard));
  }

  it('shows the page to pending accounts', async () => {
    await expect(run({ membershipPending: true })).resolves.toBe(true);
  });

  it('sends approved members on', async () => {
    await expect(run({ membershipPending: false })).resolves.toBe(tree);
  });
});
