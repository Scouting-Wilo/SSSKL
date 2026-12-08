import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { OrderService } from './order.service';
import { PaginatedOrders } from '../../../core/models/order.model';

describe('OrderService', () => {
  let service: OrderService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        OrderService,
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    service = TestBed.inject(OrderService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  it('should submit order', () => {
    const orderData = { productId: '1', quantity: 1 };
    service.submit(orderData as any).subscribe();

    const req = httpMock.expectOne('/api/v1/Order');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(orderData);
    req.flush(null);
  });

  it('sends the idempotency key with an order', () => {
    service.submit({ products: ['p1'], users: ['u1'], amount: 1, split: false } as any, 'key-1').subscribe();

    const req = httpMock.expectOne('/api/v1/Order');
    expect(req.request.headers.get('Idempotency-Key')).toBe('key-1');
    req.flush(null);
  });

  it('requests a correction with the reason', () => {
    service.requestCorrection('o1', 'Niet besteld').subscribe();

    const req = httpMock.expectOne('/api/v1/Order/o1/correction');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ reason: 'Niet besteld' });
    req.flush({});
  });

  it('lists corrections, filtered by status when given', () => {
    service.getCorrections('Pending', 10, 20).subscribe();
    const filtered = httpMock.expectOne(r => r.url === '/api/v1/Order/corrections');
    expect(filtered.request.params.get('status')).toBe('Pending');
    expect(filtered.request.params.get('skip')).toBe('10');
    filtered.flush({ items: [], totalCount: 0 });

    service.getCorrections().subscribe();
    const all = httpMock.expectOne(r => r.url === '/api/v1/Order/corrections');
    expect(all.request.params.has('status')).toBe(false);
    all.flush({ items: [], totalCount: 0 });
  });

  it('approves or rejects a correction with an optional note', () => {
    service.resolveCorrection('c1', true, 'Klopt').subscribe();
    const approve = httpMock.expectOne('/api/v1/Order/corrections/c1/approve');
    expect(approve.request.body).toEqual({ note: 'Klopt' });
    approve.flush(null);

    service.resolveCorrection('c1', false).subscribe();
    const reject = httpMock.expectOne('/api/v1/Order/corrections/c1/reject');
    expect(reject.request.body).toEqual({ note: null });
    reject.flush(null);
  });

  it('should fetch personal orders', () => {
    const mockResponse: PaginatedOrders = { items: [], totalCount: 0 };
    service.getPersonalOrders().subscribe();
    const req = httpMock.expectOne((req) => req.url.startsWith('/api/v1/Order/personal'));
    expect(req.request.method).toBe('GET');
    req.flush(mockResponse);
  });

  it('should start CSV export', () => {
    service.startCsvExport().subscribe();
    const req = httpMock.expectOne('/api/v1/Order/export/csv');
    expect(req.request.method).toBe('POST');
    req.flush({ id: 'job-1', status: 'Pending', startedAt: new Date().toISOString(), startedByUserId: 'user-1', fileName: 'Orders_Export.csv' });
  });

  it('should download generated CSV export', () => {
    service.downloadCsvExport('job-1').subscribe();
    const req = httpMock.expectOne('/api/v1/Order/export/csv/job-1/download');
    expect(req.request.method).toBe('GET');
    expect(req.request.responseType).toBe('blob');
    req.flush(new Blob(['csv']));
  });
});
