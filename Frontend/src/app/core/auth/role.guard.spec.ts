import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { Router, UrlTree } from '@angular/router';
import { firstValueFrom, Observable } from 'rxjs';
import { vi } from 'vitest';
import { roleGuard } from './role.guard';
import { AuthService } from './auth.service';

describe('roleGuard', () => {
  const tree = {} as UrlTree;
  let createUrlTree: ReturnType<typeof vi.fn>;

  function run(roles: string[], user: { roles: string[]; secondFactorRequired?: boolean } | null): Promise<boolean | UrlTree> {
    createUrlTree = vi.fn(() => tree);
    TestBed.configureTestingModule({
      providers: [
        { provide: Router, useValue: { createUrlTree } },
        { provide: AuthService, useValue: { isInitialized: signal(true), currentUser: signal(user) } },
      ],
    });
    const result = TestBed.runInInjectionContext(() => roleGuard({ data: { roles } } as any, {} as any)) as Observable<boolean | UrlTree>;
    return firstValueFrom(result);
  }

  it('lets a user with the role in', async () => {
    await expect(run(['Admin'], { roles: ['Admin'] })).resolves.toBe(true);
  });

  it('sends users without the role home', async () => {
    await expect(run(['Admin'], { roles: ['User'] })).resolves.toBe(tree);
    expect(createUrlTree).toHaveBeenCalledWith(['/']);
  });

  it('sends an admin without a second factor to the security settings', async () => {
    await expect(run(['Admin'], { roles: ['Admin'], secondFactorRequired: true })).resolves.toBe(tree);
    expect(createUrlTree).toHaveBeenCalledWith(['/settings'], { queryParams: { tab: 'security' } });
  });

  it('lets that admin in through another listed role', async () => {
    await expect(run(['Admin', 'Kiosk'], { roles: ['Admin', 'Kiosk'], secondFactorRequired: true })).resolves.toBe(true);
  });
});
