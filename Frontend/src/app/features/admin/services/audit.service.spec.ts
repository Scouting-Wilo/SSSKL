import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { AuditService } from './audit.service';

describe('AuditService', () => {
  let service: AuditService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(AuditService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('sends only the filters that are set', () => {
    service.getEntries({ category: 'TopUp', userId: null, from: '2026-12-01T00:00:00.000Z', skip: 25, take: 25 }).subscribe();

    const req = http.expectOne(r => r.url === '/api/v1/audit');
    expect(req.request.params.get('category')).toBe('TopUp');
    expect(req.request.params.get('from')).toBe('2026-12-01T00:00:00.000Z');
    expect(req.request.params.has('userId')).toBe(false);
    expect(req.request.params.has('to')).toBe(false);
    expect(req.request.params.get('skip')).toBe('25');
    req.flush({ items: [], totalCount: 0 });
  });
});
