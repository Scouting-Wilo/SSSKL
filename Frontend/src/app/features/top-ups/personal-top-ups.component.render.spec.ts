import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { MessageService } from '@openng/optimus-ui/api';
import { vi } from 'vitest';
import PersonalTopUpsComponent, { SALDO_PAGE_SIZE } from './personal-top-ups.component';
import { SaldoHistoryService } from './services/saldo-history.service';
import { AuthService } from '../../core/auth/auth.service';
import { TopUpService } from './services/top-up.service';
import { OrderService } from '../orders/services/order.service';
import { SaldoHistoryDto, SaldoHistoryEntryDto } from '../../core/models/saldo-history.model';

describe('PersonalTopUpsComponent (Mijn saldo, rendered)', () => {
  let history: { get: ReturnType<typeof vi.fn> };
  let messages: { add: ReturnType<typeof vi.fn> };
  let roles: string[];
  let disabledFeatures: string[];
  let topUps: { getInstructions: ReturnType<typeof vi.fn> };
  let orders: { deleteOrder: ReturnType<typeof vi.fn>; requestCorrection: ReturnType<typeof vi.fn> };

  const today = new Date();
  const at = (hours: number) => new Date(today.getFullYear(), today.getMonth(), today.getDate(), hours, 15).toISOString();
  const entries: SaldoHistoryEntryDto[] = [
    { id: 't1', kind: 'transferIn', createdOn: at(12), amount: 2, otherUserName: 'Bram J', description: 'Pizza', balanceAfter: 12.5 },
    { id: 'o1', kind: 'order', createdOn: at(11), amount: -1.2, productName: 'Bier', quantity: 2, otherUserName: 'Anna V', balanceAfter: 10.5 },
    { id: 'c1', kind: 'charge', createdOn: at(10), amount: -5, description: 'Contributie', balanceAfter: 11.7 },
    { id: 'u1', kind: 'topUp', createdOn: '2025-03-01T10:00:00', amount: 20, balanceAfter: 16.7 },
    { id: 's1', kind: 'transferOut', createdOn: '2025-03-01T09:00:00', amount: -3, otherUserName: 'Bram J', balanceAfter: -3.3 },
    { id: 'x1', kind: 'somethingNew', createdOn: '2025-03-01T08:00:00', amount: 1 },
  ];
  const page = (items: SaldoHistoryEntryDto[], totalCount = items.length): SaldoHistoryDto => ({ items, totalCount, currentSaldo: 12.5 });

  async function create() {
    await TestBed.configureTestingModule({
      imports: [PersonalTopUpsComponent],
      providers: [
        provideRouter([]),
        { provide: MessageService, useValue: messages },
        { provide: SaldoHistoryService, useValue: history },
        { provide: AuthService, useValue: { currentUser: signal({ id: 'me', roles, disabledFeatures }), refreshCurrentUser: vi.fn() } },
        { provide: TopUpService, useValue: topUps },
        { provide: OrderService, useValue: orders },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(PersonalTopUpsComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(() => {
    history = { get: vi.fn(() => of(page(entries))) };
    messages = { add: vi.fn() };
    roles = ['User'];
    disabledFeatures = [];
    topUps = { getInstructions: vi.fn(() => of({ configured: false, showQr: false })) };
    orders = { deleteOrder: vi.fn(() => of(void 0)), requestCorrection: vi.fn(() => of({})) };
  });

  it('shows a refunded order struck through and the refund as its own line', async () => {
    history.get.mockReturnValue(of(page([
      { id: 'r1', kind: 'refund', createdOn: at(12), amount: 3, productName: 'Bier', quantity: 2, description: 'Was dubbel' },
      { id: 'r1', kind: 'order', createdOn: at(9), amount: -3, productName: 'Bier', quantity: 2, refunded: true, canDelete: false, correctionStatus: 'Approved' },
    ])));
    const fixture = await create();
    const rows = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('.history-row'));

    expect(rows[0].textContent).toContain('Teruggestort: 2× Bier');
    expect(rows[0].textContent).toContain('Was dubbel');
    expect(rows[1].textContent).toContain('Teruggestort');
    expect(rows[1].querySelector('.line-through')).not.toBeNull();
    // Nothing left to do with a refunded order.
    expect(rows[1].querySelector('button.row-button')).toBeNull();
  });

  it('opens the actions sheet from an order line and deletes it', async () => {
    history.get.mockReturnValue(of(page([
      { id: 'o9', kind: 'order', createdOn: at(9), amount: -1.5, productName: 'Cola', quantity: 1, canDelete: true },
    ])));
    const fixture = await create();
    const component = fixture.componentInstance;
    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('button.row-button')!.click();
    fixture.detectChanges();

    expect(component.actionRow()?.entry.id).toBe('o9');
    component.confirmDelete(component.actionRow()!);
    // Accept the confirmation the sheet asks for.
    const confirmation = (component as any).confirmationService;
    expect(confirmation).toBeTruthy();
    (component as any).deleteOrder(component.actionRow()!);
    expect(orders.deleteOrder).toHaveBeenCalledWith('o9');
    expect(component.actionRow()).toBeNull();
  });

  it('asks for a correction of an order that can no longer be deleted', async () => {
    history.get.mockReturnValue(of(page([
      { id: 'o8', kind: 'order', createdOn: '2025-03-01T09:00:00', amount: -1.5, productName: 'Cola', quantity: 1, canDelete: false },
    ])));
    const fixture = await create();
    const component = fixture.componentInstance;
    component.openActions((component as any).toRow(component.entries()[0]));
    fixture.detectChanges();

    component.sendCorrection(component.actionRow()!);
    expect(orders.requestCorrection).not.toHaveBeenCalled();
    component.correctionReason.setValue('Niet besteld');
    component.sendCorrection(component.actionRow()!);

    expect(orders.requestCorrection).toHaveBeenCalledWith('o8', 'Niet besteld');
    expect(component.entries()[0].correctionStatus).toBe('Pending');
  });

  it('shows how to top up, folded, when an admin set it', async () => {
    topUps.getInstructions.mockReturnValue(of({
      configured: true, text: 'Zet je naam erbij', iban: 'NL91 ABNA 0417 1643 00', accountName: 'Scouting Wilo',
      paymentLink: 'https://bunq.me/wilo', showQr: false,
    }));
    const fixture = await create();
    const el: HTMLElement = fixture.nativeElement;
    const toggle = el.querySelector<HTMLButtonElement>('app-top-up-instructions button[aria-expanded]')!;

    expect(toggle.textContent).toContain('Zo waardeer je op');
    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    toggle.click();
    fixture.detectChanges();
    expect(el.textContent).toContain('NL91 ABNA 0417 1643 00');
    expect(el.textContent).toContain('Zet je naam erbij');
    expect(el.querySelector<HTMLAnchorElement>('a[href="https://bunq.me/wilo"]')).not.toBeNull();
  });

  it('shows the saldo and every change grouped by day, with the balance after each', async () => {
    const fixture = await create();
    const el: HTMLElement = fixture.nativeElement;

    expect(history.get).toHaveBeenCalledWith(0, SALDO_PAGE_SIZE, 'all');
    expect(el.textContent).toContain('Huidig saldo');
    const days = Array.from(el.querySelectorAll('.day-label')).map(d => d.textContent?.trim());
    expect(days[0]).toBe('Vandaag');
    expect(days).toHaveLength(2);
    const rows = Array.from(el.querySelectorAll('.history-row')).map(r => r.textContent?.replace(/\s+/g, ' ').trim());
    expect(rows[0]).toContain('Van Bram J');
    expect(rows[0]).toContain('Pizza');
    expect(rows[0]).toContain('+');
    expect(rows[1]).toContain('2× Bier');
    expect(rows[1]).toContain('besteld door Anna V');
    expect(rows[2]).toContain('Contributie');
    expect(rows[2]).toContain('Afschrijving');
    expect(rows[3]).toContain('Opwaardering');
    expect(rows[4]).toContain('Naar Bram J');
    expect(rows[5]).toContain('Saldowijziging');
    expect(el.querySelectorAll('.history-row')[0].textContent).toContain('Saldo');
    expect(el.textContent).toContain('Saldo overmaken');
  });

  it('reloads with the filter and notes that the balance is only shown on Alles', async () => {
    const fixture = await create();
    history.get.mockReturnValue(of(page([{ ...entries[1], balanceAfter: null }])));
    const chips = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('.filter-chip'));
    expect(chips.map(c => c.textContent?.trim())).toEqual(['Alles', 'Bestellingen', 'Opwaarderingen', 'Overmakingen']);

    chips[1].click();
    fixture.detectChanges();

    expect(history.get).toHaveBeenLastCalledWith(0, SALDO_PAGE_SIZE, 'orders');
    expect(chips[1].getAttribute('aria-pressed')).toBe('true');
    expect(fixture.nativeElement.querySelectorAll('.history-row')).toHaveLength(1);
    expect(fixture.nativeElement.textContent).toContain('alleen bij Alles');
  });

  it('loads more and appends', async () => {
    history.get.mockReturnValue(of(page(entries.slice(0, 2), 3)));
    const fixture = await create();
    history.get.mockReturnValue(of(page([entries[2]], 3)));
    const more = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('button')).find(b => b.textContent?.includes('Meer laden'));
    expect(more).toBeTruthy();

    more!.click();
    fixture.detectChanges();

    expect(history.get).toHaveBeenLastCalledWith(2, SALDO_PAGE_SIZE, 'all');
    expect(fixture.nativeElement.querySelectorAll('.history-row')).toHaveLength(3);
    expect(Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('button')).some(b => b.textContent?.includes('Meer laden'))).toBe(false);
  });

  it('hides the transfer button while transfers are switched off', async () => {
    disabledFeatures = ['saldoTransfers'];
    const fixture = await create();

    expect(fixture.nativeElement.querySelector('p-button[icon="pi pi-send"]')).toBeNull();
  });

  it('shows a retry instead of an empty list when the first load fails, and hides the transfer button for kiosks', async () => {
    roles = ['Kiosk'];
    history.get.mockReturnValue(throwError(() => new Error('offline')));
    const fixture = await create();

    expect(fixture.nativeElement.textContent).toContain('Laden is mislukt');
    expect(fixture.nativeElement.textContent).not.toContain('Hier staat nog niets.');
    expect(fixture.nativeElement.textContent).not.toContain('Saldo overmaken');

    history.get.mockReturnValue(of({ items: [], totalCount: 0, currentSaldo: 0 }));
    fixture.nativeElement.querySelector('app-load-error button').click();
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Hier staat nog niets.');
  });
});
