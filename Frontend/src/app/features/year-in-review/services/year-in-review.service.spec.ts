import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { YearInReviewService, hasYearInReview } from './year-in-review.service';

describe('YearInReviewService', () => {
  let service: YearInReviewService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(YearInReviewService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('keeps the loaded status, and clears it on failure or sign-out', () => {
    service.refreshStatus();
    http.expectOne('/api/v1/yearinreview').flush({ available: true, year: 2026, isPreview: false });
    expect(service.status()?.year).toBe(2026);

    service.refreshStatus();
    http.expectOne('/api/v1/yearinreview').flush(null, { status: 500, statusText: 'x' });
    expect(service.status()).toBeNull();

    service.status.set({ available: true, year: 2026, isPreview: false });
    service.clearStatus();
    expect(service.status()).toBeNull();
  });

  it('asks for a year when given one', () => {
    let withYear: unknown;
    service.getReview(2026).subscribe(review => (withYear = review));
    http.expectOne('/api/v1/yearinreview/me?year=2026').flush({ year: 2026 });
    expect(withYear).toEqual({ year: 2026 });

    let current: unknown;
    service.getReview().subscribe(review => (current = review));
    http.expectOne('/api/v1/yearinreview/me').flush({ year: 2027 });
    expect(current).toEqual({ year: 2027 });
  });

  it('is there for members and admins only', () => {
    expect(hasYearInReview(['User'])).toBe(true);
    expect(hasYearInReview(['Admin'])).toBe(true);
    expect(hasYearInReview(['Kiosk'])).toBe(false);
    expect(hasYearInReview(['Guest', 'Reviewer'])).toBe(false);
    expect(hasYearInReview(null)).toBe(false);
  });
});
