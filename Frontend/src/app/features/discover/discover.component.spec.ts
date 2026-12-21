import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { of } from 'rxjs';
import DiscoverComponent from './discover.component';
import { AuthService } from '../../core/auth/auth.service';
import { EmbeddedService } from '../../core/services/embedded.service';
import { OnboardingService } from '../onboarding/onboarding.service';
import { FeatureTourService } from './feature-tour.service';

type User = { id: string; name?: string | null; roles: string[]; disabledFeatures?: string[] };

describe('DiscoverComponent', () => {
  let currentUser: ReturnType<typeof signal<User | null>>;
  let tour: { markSeen: ReturnType<typeof vi.fn> };
  let http: HttpTestingController;

  function render(quotesStatus = 200) {
    TestBed.configureTestingModule({
      imports: [DiscoverComponent, NoopAnimationsModule],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AuthService, useValue: { currentUser } },
        { provide: EmbeddedService, useValue: { isEmbedded: false } },
        { provide: FeatureTourService, useValue: tour },
        { provide: OnboardingService, useValue: {
          get: () => of({ hasPasskey: true, hasPush: false, hasProfilePicture: false, hasCalendarFeed: false, dismissed: true }),
          dismiss: () => of(void 0),
        } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(DiscoverComponent);
    fixture.detectChanges();
    const probe = http.expectOne(r => r.url === '/api/v1/quote');
    if (quotesStatus === 200) probe.flush({ items: [], totalCount: 0 });
    else probe.flush(null, { status: quotesStatus, statusText: 'x' });
    fixture.detectChanges();
    return fixture;
  }

  const el = (fixture: ReturnType<typeof render>) => fixture.nativeElement as HTMLElement;
  const tileLinks = (fixture: ReturnType<typeof render>) =>
    Array.from(el(fixture).querySelectorAll('#discover-features a')).map(a => a.getAttribute('href'));

  beforeEach(() => {
    currentUser = signal<User | null>({ id: 'me', name: 'Sam', roles: ['User'] });
    tour = { markSeen: vi.fn() };
  });

  it('greets the member, marks the page seen and shows the checklist even when it was closed', () => {
    const fixture = render();

    expect(el(fixture).querySelector('h1')?.textContent).toContain('Ontdek wat je met SSSKL kunt');
    expect(el(fixture).textContent).toContain('Hoi Sam!');
    expect(el(fixture).textContent).toContain('Aan de slag');
    expect(el(fixture).textContent).toContain('1 van 4 gedaan');
    expect(tour.markSeen).toHaveBeenCalledTimes(1);
  });

  it('links each tile to its feature', () => {
    const links = tileLinks(render());

    expect(links).toEqual([
      '/pos', '/orders/saldo', '/orders/transfer', '/orders/personal', '/events', '/quotes', '/leaderboard',
      '/achievements', '/stats', '/users', '/notifications', '/settings?tab=security',
    ]);
  });

  it('leaves out the tiles of switched-off features', () => {
    currentUser.set({ id: 'me', roles: ['User'], disabledFeatures: ['saldoTransfers', 'events', 'quotes', 'achievements'] });

    expect(tileLinks(render())).toEqual([
      '/pos', '/orders/saldo', '/orders/personal', '/leaderboard', '/stats', '/users', '/notifications', '/settings?tab=security',
    ]);
  });

  it('leaves out quotes when they are limited to other roles', () => {
    expect(tileLinks(render(403))).not.toContain('/quotes');
  });

  it('shows guests only what they can use', () => {
    currentUser.set({ id: 'g', roles: ['Guest'] });
    const fixture = render();

    expect(tileLinks(fixture)).not.toContain('/pos');
    expect(tileLinks(fixture)).not.toContain('/orders/saldo');
    expect(tileLinks(fixture)).not.toContain('/orders/transfer');
    expect(el(fixture).textContent).toContain('hier zie je alles op een rij');
    expect(el(fixture).querySelector('.discover-cta')).toBeNull();
  });

  it('links to the app stores', () => {
    const hrefs = Array.from(el(render()).querySelectorAll('a[target=_blank]')).map(a => a.getAttribute('href'));

    expect(hrefs.some(h => !!h && new URL(h).hostname === 'play.google.com')).toBe(true);
  });

  it('scrolls to the features without a fragment link, which would reload the app', () => {
    const fixture = render();
    const root = el(fixture);
    expect(root.querySelector('a[href^="#"]')).toBeNull();
    const section = root.querySelector('#discover-features') as HTMLElement;
    const scroll = vi.fn();
    section.scrollIntoView = scroll;

    const browse = Array.from(root.querySelectorAll('button')).find(b => b.textContent?.includes('Bekijk alles'))!;
    browse.click();

    expect(scroll).toHaveBeenCalled();
    expect(document.activeElement?.id).toBe('discover-features-title');
  });
});
