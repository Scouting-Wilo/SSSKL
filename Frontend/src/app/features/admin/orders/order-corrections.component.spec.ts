import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { MessageService } from '@openng/optimus-ui/api';
import { vi } from 'vitest';
import { OrderCorrectionsComponent } from './order-corrections.component';
import { OrderService } from '../../orders/services/order.service';
import { LanguageService } from '../../../core/services/language.service';
import { OrderCorrectionDto } from '../../../core/models/order.model';

describe('OrderCorrectionsComponent', () => {
  const correction: OrderCorrectionDto = {
    id: 'c1', createdOn: '2026-01-03T10:00:00Z', orderId: 'o1', orderCreatedOn: '2026-01-01T10:00:00Z',
    productName: 'Bier', amount: 2, paid: 3, userId: 'u1', userFullName: 'Jan J', reason: 'Niet besteld', status: 'Pending'
  };
  let orderService: { getCorrections: ReturnType<typeof vi.fn>; resolveCorrection: ReturnType<typeof vi.fn> };
  let messageService: { add: ReturnType<typeof vi.fn> };

  async function render() {
    await TestBed.configureTestingModule({
      imports: [OrderCorrectionsComponent, NoopAnimationsModule],
      providers: [
        { provide: OrderService, useValue: orderService },
        { provide: MessageService, useValue: messageService },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(OrderCorrectionsComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(() => {
    orderService = {
      getCorrections: vi.fn(() => of({ items: [correction], totalCount: 1 })),
      resolveCorrection: vi.fn(() => of(void 0)),
    };
    messageService = { add: vi.fn() };
  });

  it('lists the pending requests with the member, the order and the reason', async () => {
    const fixture = await render();
    const text = (fixture.nativeElement as HTMLElement).textContent;

    expect(orderService.getCorrections).toHaveBeenCalledWith('Pending', 0, 50);
    expect(text).toContain('Jan J');
    expect(text).toContain('Bier');
    expect(text).toContain('Niet besteld');
  });

  it('says so when there is nothing to handle', async () => {
    orderService.getCorrections.mockReturnValue(of({ items: [], totalCount: 0 }));
    const fixture = await render();

    expect(fixture.nativeElement.textContent).toContain(TestBed.inject(LanguageService).t().corrections_none);
  });

  it('approves with the note, removes the request and tells the orders page', async () => {
    const fixture = await render();
    const component = fixture.componentInstance;
    const resolved = vi.fn();
    component.resolved.subscribe(resolved);

    component.setNote('c1', ' Klopt ');
    component.resolve(correction, true);

    expect(orderService.resolveCorrection).toHaveBeenCalledWith('c1', true, 'Klopt');
    expect(component.corrections()).toEqual([]);
    expect(resolved).toHaveBeenCalled();
  });

  it('rejecting does not reload the orders', async () => {
    const fixture = await render();
    const component = fixture.componentInstance;
    const resolved = vi.fn();
    component.resolved.subscribe(resolved);

    component.resolve(correction, false);

    expect(orderService.resolveCorrection).toHaveBeenCalledWith('c1', false, undefined);
    expect(resolved).not.toHaveBeenCalled();
  });

  it('reloads when another admin was first', async () => {
    orderService.resolveCorrection.mockReturnValue(throwError(() => new HttpErrorResponse({
      status: 409, error: { detail: 'Dit correctieverzoek is al afgehandeld.' }
    })));
    const fixture = await render();

    fixture.componentInstance.resolve(correction, true);

    expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({ detail: 'Dit correctieverzoek is al afgehandeld.' }));
    expect(orderService.getCorrections).toHaveBeenCalledTimes(2);
  });
});
