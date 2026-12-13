import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { SaldoTransferService } from './saldo-transfer.service';

describe('SaldoTransferService', () => {
  let service: SaldoTransferService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(SaldoTransferService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('loads the personal history with paging', () => {
    service.getPersonal(15, 30).subscribe();
    const req = http.expectOne(r => r.url === '/api/v1/saldotransfer');
    expect(req.request.params.get('skip')).toBe('15');
    expect(req.request.params.get('take')).toBe('30');
    req.flush({ items: [], totalCount: 0 });
  });

  it('loads the recipients', () => {
    service.getRecipients().subscribe();
    http.expectOne('/api/v1/saldotransfer/recipients').flush([]);
  });

  it('sends with the idempotency key', () => {
    service.send({ recipientId: 'b', amount: 5 }, 'key-1').subscribe();
    const req = http.expectOne(r => r.method === 'POST' && r.url === '/api/v1/saldotransfer');
    expect(req.request.headers.get('Idempotency-Key')).toBe('key-1');
    expect(req.request.body).toEqual({ recipientId: 'b', amount: 5 });
    req.flush({});
  });
});
