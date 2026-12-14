import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { MessageService } from '@openng/optimus-ui/api';
import { vi } from 'vitest';
import PersonalOrdersComponent from './personal-orders.component';
import { OrderService } from './services/order.service';
import { AuthService } from '../../core/auth/auth.service';
import { LanguageService } from '../../core/services/language.service';
import { OrderDto } from '../../core/models/order.model';

describe('PersonalOrdersComponent corrections (rendered)', () => {
  const base = { createdOn: '2026-01-01T10:00:00Z', amount: 1, paid: 2 };
  const recent: OrderDto = { ...base, id: 'recent', productName: 'Cola', userFullName: '', canDelete: true };
  const old: OrderDto = { ...base, id: 'old', productName: 'Bier', userFullName: '', canDelete: false };
  const pending: OrderDto = { ...base, id: 'pending', productName: 'Fris', userFullName: '', canDelete: false, correctionStatus: 'Pending' };
  const legacy: OrderDto = { ...base, id: 'legacy', productName: 'Chips', userFullName: '' };
  const rejected: OrderDto = { ...base, id: 'rejected', productName: 'Wijn', userFullName: '', canDelete: false, correctionStatus: 'Rejected' };

  let orderService: { getPersonalOrders: ReturnType<typeof vi.fn>; getMonthlySpending: ReturnType<typeof vi.fn>; requestCorrection: ReturnType<typeof vi.fn> };
  let messageService: { add: ReturnType<typeof vi.fn> };

  async function render() {
    await TestBed.configureTestingModule({
      imports: [PersonalOrdersComponent, NoopAnimationsModule],
      providers: [
        provideRouter([]),
        { provide: MessageService, useValue: messageService },
        { provide: OrderService, useValue: orderService },
        { provide: AuthService, useValue: { refreshCurrentUser: vi.fn() } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(PersonalOrdersComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  const row = (el: HTMLElement, product: string) =>
    Array.from(el.querySelectorAll('tbody tr')).find(tr => tr.textContent?.includes(product)) as HTMLElement;

  beforeEach(() => {
    orderService = {
      getPersonalOrders: vi.fn(() => of({ items: [recent, old, pending, legacy, rejected], totalCount: 5 })),
      getMonthlySpending: vi.fn(() => of([])),
      requestCorrection: vi.fn(() => of({ id: 'c1', status: 'Pending' })),
    };
    messageService = { add: vi.fn() };
  });

  it('offers delete while allowed, "Klopt niet" after, and shows a pending request', async () => {
    const fixture = await render();
    const el: HTMLElement = fixture.nativeElement;
    const t = TestBed.inject(LanguageService).t();

    expect(row(el, 'Cola').querySelector(`[aria-label="${t.delete}"]`)).not.toBeNull();
    expect(row(el, 'Chips').querySelector(`[aria-label="${t.delete}"]`)).not.toBeNull();
    expect(row(el, 'Bier').querySelector(`[aria-label="${t.delete}"]`)).toBeNull();
    expect(row(el, 'Bier').textContent).toContain(t.order_wrong);
    expect(row(el, 'Fris').textContent).toContain(t.correction_pending);
  });

  it('sends the reason and marks the order as pending', async () => {
    const fixture = await render();
    const component = fixture.componentInstance;

    component.openCorrection(old);
    component.correctionReason.setValue('  Niet besteld ');
    component.sendCorrection();
    fixture.detectChanges();

    expect(orderService.requestCorrection).toHaveBeenCalledWith('old', 'Niet besteld');
    expect(component.correctionOrder()).toBeNull();
    expect(component.orders().find(o => o.id === 'old')?.correctionStatus).toBe('Pending');
    expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'success' }));
  });

  it('does not send an empty reason', async () => {
    const fixture = await render();
    const component = fixture.componentInstance;

    component.openCorrection(old);
    component.correctionReason.setValue('   ');
    component.sendCorrection();

    expect(orderService.requestCorrection).not.toHaveBeenCalled();
    expect(component.correctionReason.touched).toBe(true);
  });

  it('shows the API message when a request is already open', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    orderService.requestCorrection.mockReturnValue(throwError(() => new HttpErrorResponse({
      status: 409, error: { detail: 'Voor deze bestelling loopt al een correctieverzoek.' }
    })));
    const fixture = await render();
    const component = fixture.componentInstance;

    component.openCorrection(old);
    component.correctionReason.setValue('Niet besteld');
    component.sendCorrection();

    expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({
      severity: 'error', detail: 'Voor deze bestelling loopt al een correctieverzoek.'
    }));
    expect(component.correctionOrder()).not.toBeNull();
  });

  it('shows a rejected request and still offers "Klopt niet"', async () => {
    const fixture = await render();
    const t = TestBed.inject(LanguageService).t();
    const wine = row(fixture.nativeElement, 'Wijn');

    expect(wine.textContent).toContain(t.correction_rejected);
    expect(wine.textContent).toContain(t.order_wrong);
  });

  it('opens the dialog from the row and shows the validation message', async () => {
    const fixture = await render();
    const t = TestBed.inject(LanguageService).t();
    const button = Array.from(row(fixture.nativeElement, 'Bier').querySelectorAll('button'))
      .find(b => b.textContent?.includes(t.order_wrong)) as HTMLButtonElement;

    button.click();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.componentInstance.correctionReason.markAsTouched();
    fixture.detectChanges();

    expect(fixture.componentInstance.correctionOrder()?.id).toBe('old');
    expect(document.body.textContent).toContain(t.correction_reason_required);

    fixture.componentInstance.closeCorrection();
    fixture.detectChanges();
    expect(fixture.componentInstance.correctionOrder()).toBeNull();
  });

  it('shows a general error for other failures', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    orderService.requestCorrection.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500 })));
    const fixture = await render();
    const component = fixture.componentInstance;
    const t = TestBed.inject(LanguageService).t();

    component.openCorrection(old);
    component.correctionReason.setValue('Niet besteld');
    component.sendCorrection();

    expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error', detail: t.error }));
  });
});
