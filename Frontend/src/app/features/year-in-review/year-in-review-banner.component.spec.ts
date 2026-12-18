import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideRouter } from '@angular/router';
import { vi } from 'vitest';
import { YearInReviewBannerComponent, YEAR_IN_REVIEW_DISMISSED_KEY } from './year-in-review-banner.component';
import { YearInReviewService } from './services/year-in-review.service';
import { YearInReviewStatusDto } from '../../core/models/year-in-review.model';
import { AuthService } from '../../core/auth/auth.service';
import { EmbeddedService } from '../../core/services/embedded.service';

describe('YearInReviewBannerComponent', () => {
  let status: ReturnType<typeof signal<YearInReviewStatusDto | null>>;
  let refreshStatus: ReturnType<typeof vi.fn>;

  function render(options: { roles?: string[]; embedded?: boolean } = {}) {
    TestBed.configureTestingModule({
      imports: [YearInReviewBannerComponent],
      providers: [
        provideRouter([]),
        { provide: YearInReviewService, useValue: { status, refreshStatus } },
        { provide: AuthService, useValue: { currentUser: signal({ id: 'me', roles: options.roles ?? ['User'] }) } },
        { provide: EmbeddedService, useValue: { isEmbedded: options.embedded ?? false } },
      ],
    });
    const fixture = TestBed.createComponent(YearInReviewBannerComponent);
    fixture.detectChanges();
    return fixture;
  }

  const banner = (fixture: { nativeElement: unknown }) => (fixture.nativeElement as HTMLElement).querySelector('.yir-banner');

  beforeEach(() => {
    localStorage.clear();
    status = signal<YearInReviewStatusDto | null>({ available: true, year: 2026, isPreview: false });
    refreshStatus = vi.fn();
  });

  it('shows the banner while the Jaaroverzicht is live', () => {
    const fixture = render();
    expect(banner(fixture)?.textContent).toContain('Je jaaroverzicht 2026 staat klaar');
    expect(banner(fixture)?.querySelector('a')?.getAttribute('href')).toBe('/jaaroverzicht');
    expect(refreshStatus).not.toHaveBeenCalled();
  });

  it('loads the status when nothing is known yet', () => {
    status.set(null);
    const fixture = render();
    expect(refreshStatus).toHaveBeenCalled();
    expect(banner(fixture)).toBeNull();
  });

  it('stays hidden for previews, kiosks and the app', () => {
    status.set({ available: true, year: 2026, isPreview: true });
    expect(banner(render())).toBeNull();
    TestBed.resetTestingModule();
    status.set({ available: true, year: 2026, isPreview: false });
    expect(banner(render({ roles: ['Kiosk'] }))).toBeNull();
    TestBed.resetTestingModule();
    expect(banner(render({ embedded: true }))).toBeNull();
  });

  it('remembers closing it for that year', () => {
    const fixture = render();
    fixture.componentInstance.dismiss(2026);
    fixture.detectChanges();
    expect(banner(fixture)).toBeNull();
    expect(localStorage.getItem(YEAR_IN_REVIEW_DISMISSED_KEY + 'me')).toBe('2026');

    TestBed.resetTestingModule();
    expect(banner(render())).toBeNull();

    TestBed.resetTestingModule();
    status.set({ available: true, year: 2027, isPreview: false });
    expect(banner(render())).not.toBeNull();
  });
});
