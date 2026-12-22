import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { MessageService, ConfirmationService } from '@openng/optimus-ui/api';
import OrdersComponent from './orders.component';
import { OrderService } from '../../orders/services/order.service';
import { AuthService } from '../../../core/auth/auth.service';

describe('OrdersComponent', () => {
  let httpMock: HttpTestingController;
  let messageService: { add: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    vi.useFakeTimers();
    messageService = { add: vi.fn() };

    TestBed.configureTestingModule({
      imports: [OrdersComponent],
      providers: [
        OrderService,
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: MessageService, useValue: messageService },
        { provide: ConfirmationService, useValue: { confirm: vi.fn() } },
        { provide: AuthService, useValue: { refreshCurrentUser: vi.fn() } }
      ]
    });
    TestBed.overrideComponent(OrdersComponent, { set: { template: '' } });
    httpMock = TestBed.inject(HttpTestingController);

    Object.defineProperty(window.URL, 'createObjectURL', {
      configurable: true,
      value: vi.fn(() => 'blob:orders-csv')
    });
    Object.defineProperty(window.URL, 'revokeObjectURL', {
      configurable: true,
      value: vi.fn()
    });
  });

  afterEach(() => {
    vi.useRealTimers();
    httpMock.verify();
  });

  it('starts CSV export, polls until completed, and downloads the generated file', () => {
    const fixture = TestBed.createComponent(OrdersComponent);
    const component = fixture.componentInstance;

    (component as any).executeExport();

    const startReq = httpMock.expectOne('/api/v1/Order/export/csv');
    expect(startReq.request.method).toBe('POST');
    expect(startReq.request.body).toEqual({ from: null, to: null });
    startReq.flush({
      id: 'job-1',
      status: 'Pending',
      startedAt: '2026-09-19T00:00:00Z',
      startedByUserId: 'admin',
      fileName: 'Orders_Export_2026-09-19.csv'
    });

    vi.advanceTimersByTime(3000);

    const statusReq = httpMock.expectOne('/api/v1/Order/export/csv/job-1');
    expect(statusReq.request.method).toBe('GET');
    statusReq.flush({
      id: 'job-1',
      status: 'Completed',
      startedAt: '2026-09-19T00:00:00Z',
      completedAt: '2026-09-19T00:00:01Z',
      startedByUserId: 'admin',
      fileName: 'Orders_Export_2026-09-19.csv'
    });

    const downloadReq = httpMock.expectOne('/api/v1/Order/export/csv/job-1/download');
    expect(downloadReq.request.method).toBe('GET');
    expect(downloadReq.request.responseType).toBe('blob');
    downloadReq.flush(new Blob(['OrderId']));

    expect(component.exporting()).toBe(false);
    expect(window.URL.createObjectURL).toHaveBeenCalled();
    expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'success' }));
  });

  it('opens the export dialog on this month and sends the chosen days', () => {
    vi.setSystemTime(new Date(2026, 11, 22, 12, 0, 0));
    const fixture = TestBed.createComponent(OrdersComponent);
    const component = fixture.componentInstance;

    component.openExportDialog();
    expect(component.exportDialogVisible()).toBe(true);
    expect(component.exportPreset()).toBe('thisMonth');

    component.applyExportPreset('lastMonth');
    component.startExport();

    const startReq = httpMock.expectOne('/api/v1/Order/export/csv');
    expect(startReq.request.body).toEqual({ from: '2026-11-01', to: '2026-11-30' });
    expect(component.exportDialogVisible()).toBe(false);
    startReq.flush({ id: 'job-2', status: 'Completed', startedAt: '', startedByUserId: 'admin', fileName: 'Orders_Export_2026-11-01_2026-11-30.csv' });
    httpMock.expectOne('/api/v1/Order/export/csv/job-2/download').flush(new Blob(['OrderId']));
  });

  it('keeps the dialog open and sends nothing while the end lies before the start', () => {
    const fixture = TestBed.createComponent(OrdersComponent);
    const component = fixture.componentInstance;
    component.openExportDialog();

    component.exportForm.setValue({ from: new Date(2026, 4, 2), to: new Date(2026, 4, 1) });
    component.startExport();

    expect(component.exportRangeInvalid()).toBe(true);
    expect(component.exportDialogVisible()).toBe(true);
    httpMock.expectNone('/api/v1/Order/export/csv');
  });

  it('exports everything with "Alles" and an open end with a cleared date', () => {
    const fixture = TestBed.createComponent(OrdersComponent);
    const component = fixture.componentInstance;
    component.openExportDialog();

    component.applyExportPreset('all');
    component.startExport();
    expect(httpMock.expectOne('/api/v1/Order/export/csv').request.body).toEqual({ from: null, to: null });

    component.exporting.set(false);
    component.exportForm.setValue({ from: new Date(2026, 0, 15), to: null });
    component.startExport();
    expect(httpMock.match('/api/v1/Order/export/csv')[0].request.body).toEqual({ from: '2026-01-15', to: null });
  });
});
