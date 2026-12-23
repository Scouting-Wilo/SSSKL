import { Injectable, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, catchError, of, tap } from 'rxjs';

/** What waits for an admin (GET /api/v1/admin/todo). */
export interface AdminTodo {
  pendingAccounts: number;
  openCorrections: number;
  openProductWishes: number;
  lowStockProducts: number;
  /** Members below `minimumSaldo`, or below € 0 when there is none. */
  membersBelowMinimum: number;
  minimumSaldo: number | null;
  lowStockThreshold: number;
  total: number;
}

export interface TreasuryDebtor {
  userId: string;
  fullName: string;
  saldo: number;
  lastOrderOn: string | null;
  archivedOn: string | null;
}

export interface TreasuryMonth {
  /** yyyy-MM */
  month: string;
  revenue: number;
  items: number;
  topUps: number;
  charges: number;
}

/** The treasurer's overview (GET /api/v1/admin/treasury). */
export interface Treasury {
  totalSaldo: number;
  totalCredit: number;
  totalDebt: number;
  debtors: TreasuryDebtor[];
  /** Newest first, the current month included. */
  months: TreasuryMonth[];
}

/**
 * The admin overviews. `todo` is shared: the sidebar shows its counts on the admin menu entries and the "Te doen" page
 * shows it in full. It is refreshed at most once a minute unless forced (after handling something).
 */
@Injectable({ providedIn: 'root' })
export class AdminOverviewService {
  static readonly REFRESH_MS = 60_000;

  private readonly http = inject(HttpClient);
  private lastRefresh = 0;

  readonly todo = signal<AdminTodo | null>(null);

  refreshTodo(force = false): Observable<AdminTodo | null> {
    const now = Date.now();
    if (!force && now - this.lastRefresh < AdminOverviewService.REFRESH_MS) return of(this.todo());
    this.lastRefresh = now;
    return this.http.get<AdminTodo>('/api/v1/admin/todo').pipe(
      tap((todo) => this.todo.set(todo)),
      // The menu counts are extras: an admin without a second factor (403) or an offline moment shows none.
      catchError(() => {
        this.todo.set(null);
        return of(null);
      }),
    );
  }

  /** Signed out or no longer an admin: forget the counts. */
  clear(): void {
    this.todo.set(null);
    this.lastRefresh = 0;
  }

  getTreasury(months = 12): Observable<Treasury> {
    return this.http.get<Treasury>('/api/v1/admin/treasury', { params: { months } });
  }
}
