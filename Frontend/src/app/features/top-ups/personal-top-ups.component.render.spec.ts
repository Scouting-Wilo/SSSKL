import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { MessageService } from '@openng/optimus-ui/api';
import { vi } from 'vitest';
import PersonalTopUpsComponent, { SALDO_PAGE_SIZE } from './personal-top-ups.component';
import { SaldoHistoryService } from './services/saldo-history.service';
import { AuthService } from '../../core/auth/auth.service';
import { SaldoHistoryDto, SaldoHistoryEntryDto } from '../../core/models/saldo-history.model';

describe('PersonalTopUpsComponent (Mijn saldo, rendered)', () => {
  let history: { get: ReturnType<typeof vi.fn> };
  let messages: { add: ReturnType<typeof vi.fn> };
  let roles: string[];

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
        { provide: AuthService, useValue: { currentUser: signal({ id: 'me', roles }) } },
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

  it('shows an empty state, hides the transfer button for kiosks, and toasts a failed load', async () => {
    roles = ['Kiosk'];
    history.get.mockReturnValue(throwError(() => new Error('offline')));
    const fixture = await create();

    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error' }));
    expect(fixture.nativeElement.textContent).toContain('Hier staat nog niets.');
    expect(fixture.nativeElement.textContent).not.toContain('Saldo overmaken');
  });
});
