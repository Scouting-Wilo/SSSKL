import { TestBed } from '@angular/core/testing';
import { LOCALE_ID } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeNl from '@angular/common/locales/nl';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { MonthlySpendingComponent } from './monthly-spending.component';
import { OrderService } from '../services/order.service';
import { MonthlySpendingDto } from '../../../core/models/order.model';

registerLocaleData(localeNl);

describe('MonthlySpendingComponent', () => {
  const months: MonthlySpendingDto[] = [
    { year: 2026, month: 4, total: 10, amount: 5, products: [{ productName: 'Bier', amount: 5, total: 10 }] },
    { year: 2026, month: 5, total: 0, amount: 0, products: [] },
    { year: 2026, month: 6, total: 5, amount: 3, products: [{ productName: 'Cola', amount: 2, total: 3 }, { productName: 'Chips', amount: 1, total: 2 }] },
  ];

  function create(service: Partial<Record<keyof OrderService, unknown>>) {
    TestBed.configureTestingModule({
      imports: [MonthlySpendingComponent],
      providers: [
        { provide: OrderService, useValue: service },
        { provide: LOCALE_ID, useValue: 'nl-NL' },
      ],
    });
    const fixture = TestBed.createComponent(MonthlySpendingComponent);
    fixture.detectChanges();
    return fixture;
  }

  it('draws a bar per month relative to the highest month and selects the latest', () => {
    const service = { getMonthlySpending: vi.fn(() => of(months)) };
    const fixture = create(service);
    const el: HTMLElement = fixture.nativeElement;
    const c = fixture.componentInstance;

    expect(service.getMonthlySpending).toHaveBeenCalledWith(12);
    expect(c.bars().map(b => b.height)).toEqual([100, 0, 50]);
    expect(c.yearTotal()).toBe(15);
    expect(el.querySelectorAll('.bar-col')).toHaveLength(3);
    expect(el.querySelectorAll('.bar-col')[2].getAttribute('aria-pressed')).toBe('true');
    expect(el.textContent).toContain('juni 2026');
    expect(el.textContent?.replace(/\s+/g, ' ')).toContain('2× Cola');
  });

  it('shows another month when its bar is tapped', () => {
    const fixture = create({ getMonthlySpending: vi.fn(() => of(months)) });
    const el: HTMLElement = fixture.nativeElement;

    el.querySelectorAll<HTMLButtonElement>('.bar-col')[1].click();
    fixture.detectChanges();

    expect(el.textContent).toContain('mei 2026');
    expect(el.textContent).toContain('Geen bestellingen deze maand.');
  });

  it('shows an error when loading fails', () => {
    const fixture = create({ getMonthlySpending: vi.fn(() => throwError(() => new Error('x'))) });

    expect(fixture.componentInstance.error()).toBe(true);
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Laden van gegevens mislukt');
  });
});
