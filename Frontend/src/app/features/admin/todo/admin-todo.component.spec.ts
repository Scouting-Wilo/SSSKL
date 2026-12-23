import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { signal } from '@angular/core';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { registerLocaleData } from '@angular/common';
import localeNl from '@angular/common/locales/nl';

registerLocaleData(localeNl, 'nl-NL');
import AdminTodoComponent from './admin-todo.component';
import { AdminOverviewService, AdminTodo } from '../services/admin-overview.service';

describe('AdminTodoComponent', () => {
  function create(todo: AdminTodo | null) {
    const state = signal<AdminTodo | null>(null);
    const overview = { todo: state, refreshTodo: vi.fn(() => { state.set(todo); return of(todo); }) };
    TestBed.configureTestingModule({
      imports: [AdminTodoComponent],
      providers: [provideRouter([]), { provide: AdminOverviewService, useValue: overview }],
    });
    const fixture = TestBed.createComponent(AdminTodoComponent);
    fixture.detectChanges();
    return { element: fixture.nativeElement as HTMLElement, overview };
  }

  const todo: AdminTodo = {
    pendingAccounts: 2, openCorrections: 0, openProductWishes: 1, lowStockProducts: 3, membersBelowMinimum: 4,
    minimumSaldo: -10, lowStockThreshold: 5, total: 10,
  };

  it('lists each kind of work with its count and a way to handle it', () => {
    const { element, overview } = create(todo);
    expect(overview.refreshTodo).toHaveBeenCalledWith(true);
    const rows = Array.from(element.querySelectorAll('.todo-row'));
    expect(rows).toHaveLength(5);
    expect(rows[0].textContent).toContain('Accounts wachten op goedkeuring');
    expect(rows[1].classList).toContain('is-done');
    expect(rows[3].textContent).toContain('voorraad 5 of minder');
    expect(rows[4].textContent).toContain('minimumsaldo');
    expect(rows[4].textContent).toContain('-10,00');
  });

  it('says when there is nothing to do, and speaks of negative saldos without a minimum', () => {
    const { element } = create({ ...todo, pendingAccounts: 0, openProductWishes: 0, lowStockProducts: 0, membersBelowMinimum: 0, minimumSaldo: null, total: 0 });
    expect(element.textContent).toContain('Niets te doen');
    expect(element.textContent).toContain('Leden met een negatief saldo');
  });

  it('offers a retry when loading fails', () => {
    const { element } = create(null);
    expect(element.querySelector('[role="alert"]')?.textContent).toContain('kon niet worden geladen');
  });
});
