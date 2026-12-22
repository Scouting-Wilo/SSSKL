import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { SiteSearchService } from './site-search.service';

describe('SiteSearchService', () => {
  let service: SiteSearchService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(SiteSearchService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('asks the search API for the query, 5 per group by default', () => {
    const results = { query: 'jan', members: [], events: [], quotes: [], products: [] };
    let received: unknown;
    service.search('jan').subscribe((r) => (received = r));

    const request = http.expectOne((r) => r.url === '/api/v1/search');
    expect(request.request.method).toBe('GET');
    expect(request.request.params.get('q')).toBe('jan');
    expect(request.request.params.get('take')).toBe('5');
    request.flush(results);
    expect(received).toEqual(results);
  });

  it('passes another page size', () => {
    service.search('jan', 10).subscribe();
    expect(http.expectOne((r) => r.url === '/api/v1/search').request.params.get('take')).toBe('10');
  });

  it('counts the requests to open the search dialog', () => {
    expect(service.openRequests()).toBe(0);
    service.requestOpen();
    service.requestOpen();
    expect(service.openRequests()).toBe(2);
  });
});
