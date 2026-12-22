import { registerLocaleData } from '@angular/common';
import localeNl from '@angular/common/locales/nl';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { HttpClient } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import MoreComponent from './more.component';
import { AuthService } from '../../core/auth/auth.service';
import { SiteSearchService } from '../../layout/site-search/site-search.service';
import { YearInReviewService } from '../year-in-review/services/year-in-review.service';

registerLocaleData(localeNl, 'nl-NL');

interface TestUser { fullName: string; saldo: number; roles: string[]; disabledFeatures?: string[] }

function render(user: TestUser) {
  const search = { requestOpen: vi.fn() };
  const logout = vi.fn();
  TestBed.configureTestingModule({
    imports: [MoreComponent],
    providers: [
      provideRouter([]),
      { provide: AuthService, useValue: { currentUser: signal(user), isAuthenticated: signal(true), logout } },
      { provide: HttpClient, useValue: { get: vi.fn().mockReturnValue(of({})) } },
      { provide: SiteSearchService, useValue: search },
      { provide: YearInReviewService, useValue: { status: signal(null) } },
    ],
  });
  const fixture = TestBed.createComponent(MoreComponent);
  fixture.detectChanges();
  return { root: fixture.nativeElement as HTMLElement, search, logout };
}

const links = (root: HTMLElement) => [...root.querySelectorAll('a')].map(a => a.getAttribute('href'));

describe('MoreComponent (render)', () => {
  it('lists the menu without the pages that have a tab', () => {
    const { root } = render({ fullName: 'Anna', saldo: 5, roles: ['User'] });

    expect(links(root)).toEqual(expect.arrayContaining(['/profile', '/orders/personal', '/quotes', '/leaderboard', '/users', '/settings']));
    expect(links(root)).not.toEqual(expect.arrayContaining(['/pos']));
    expect(links(root).filter(l => l === '/orders/saldo' || l === '/events')).toEqual([]);
    expect(links(root).some(l => l?.startsWith('/admin'))).toBe(false);
  });

  it('shows the admin group to admins', () => {
    const { root } = render({ fullName: 'Bert', saldo: 0, roles: ['Admin'] });

    expect(root.textContent).toContain('Administratie');
    expect(links(root)).toEqual(expect.arrayContaining(['/admin/products', '/admin/global-settings']));
  });

  it('opens the site search and signs out', () => {
    const { root, search, logout } = render({ fullName: 'Anna', saldo: -1, roles: ['User'] });

    root.querySelector<HTMLButtonElement>('button[aria-haspopup="dialog"]')!.click();
    expect(search.requestOpen).toHaveBeenCalled();
    expect(root.querySelector('.negative')).not.toBeNull();

    [...root.querySelectorAll('button')].find(b => b.textContent?.includes('Uitloggen'))!.click();
    expect(logout).toHaveBeenCalled();
  });

  it('has no search for review accounts', () => {
    const { root } = render({ fullName: 'Review', saldo: 0, roles: ['Reviewer'] });

    expect(root.querySelector('button[aria-haspopup="dialog"]')).toBeNull();
  });
});
