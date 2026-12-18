import { Component, ChangeDetectionStrategy, LOCALE_ID, computed, inject, signal } from '@angular/core';
import { CurrencyPipe, formatDate } from '@angular/common';
import { RouterLink } from '@angular/router';
import { ButtonModule } from '@openng/optimus-ui/button';
import { SkeletonModule } from '@openng/optimus-ui/skeleton';
import { MessageService } from '@openng/optimus-ui/api';
import { finalize } from 'rxjs';
import { SaldoHistoryService } from './services/saldo-history.service';
import { SaldoHistoryEntryDto, SaldoHistoryFilter } from '../../core/models/saldo-history.model';
import { LanguageService } from '../../core/services/language.service';
import { AuthService } from '../../core/auth/auth.service';
import { friendlyDate } from '../../shared/pipes/friendly-date.pipe';
import { FilterChipOption, FilterChipsComponent } from '../../shared/components/filter-chips/filter-chips.component';

/** Lines per "Meer laden". */
export const SALDO_PAGE_SIZE = 25;

interface HistoryRow {
  entry: SaldoHistoryEntryDto;
  icon: string;
  title: string;
  detail: string;
  positive: boolean;
}

interface HistoryDay {
  label: string;
  rows: HistoryRow[];
}

/**
 * Mijn saldo: everything that changed the saldo in one list (orders, top-ups and charges, transfers), grouped by day,
 * with the balance after each line.
 */
@Component({
  selector: 'app-personal-top-ups',
  imports: [RouterLink, ButtonModule, SkeletonModule, CurrencyPipe, FilterChipsComponent],
  template: `
    <div class="max-w-3xl mx-auto flex flex-col gap-5">
      <div class="flex justify-between items-center gap-3 flex-wrap">
        <h1 class="text-2xl font-bold m-0 text-surface-900 dark:text-surface-0">{{ ls.t().my_saldo }}</h1>
        <div class="flex items-center gap-2">
          @if (canTransfer()) {
            <p-button icon="pi pi-send" [label]="ls.t().saldo_transfer" [outlined]="true" routerLink="/orders/transfer" />
          }
          <p-button icon="pi pi-refresh" [rounded]="true" [outlined]="true" (onClick)="reload()" [ariaLabel]="ls.t().refresh"
            [loading]="loading() && entries().length > 0" />
        </div>
      </div>

      <section class="balance-card rounded-2xl p-5 flex items-center justify-between gap-4" aria-labelledby="saldo-now">
        <div>
          <h2 id="saldo-now" class="m-0 text-sm font-semibold uppercase tracking-wider opacity-80">{{ ls.t().saldo_current }}</h2>
          <p class="m-0 mt-1 text-4xl font-bold tabular-nums" [class.negative]="currentSaldo() < 0">
            {{ currentSaldo() | currency:'EUR':'symbol':'1.2-2' }}
          </p>
        </div>
        <i class="pi pi-wallet text-4xl opacity-60" aria-hidden="true"></i>
      </section>

      <app-filter-chips [options]="filterOptions()" [label]="ls.t().saldo_history_filter" [value]="filter()" (valueChange)="setFilter($event)" />

      @if (loading() && entries().length === 0) {
        <div class="flex flex-col gap-3" aria-busy="true" [attr.aria-label]="ls.t().loading">
          @for (i of [1, 2, 3, 4, 5]; track i) { <p-skeleton height="3.75rem" borderRadius="0.875rem" /> }
        </div>
      } @else if (days().length === 0) {
        <div class="flex flex-col items-center text-center gap-2 p-10 rounded-2xl border border-dashed border-surface-300 dark:border-surface-600 text-surface-600 dark:text-surface-300">
          <i class="pi pi-inbox text-4xl opacity-50" aria-hidden="true"></i>
          <p class="m-0 font-medium">{{ ls.t().saldo_history_empty }}</p>
        </div>
      } @else {
        @for (day of days(); track day.label) {
          <section [attr.aria-label]="day.label">
            <h2 class="day-label m-0 mb-2 text-sm font-semibold text-surface-600 dark:text-surface-300">{{ day.label }}</h2>
            <ul class="list-none m-0 p-0 rounded-2xl overflow-hidden ring-1 ring-surface-200 dark:ring-surface-700 bg-surface-0 dark:bg-surface-900">
              @for (row of day.rows; track row.entry.id + row.entry.kind) {
                <li class="history-row flex items-center gap-3 px-4 py-3">
                  <span class="icon-bubble" [class.in]="row.positive" aria-hidden="true"><i [class]="'pi ' + row.icon"></i></span>
                  <span class="flex flex-col min-w-0 flex-1">
                    <span class="font-semibold text-surface-900 dark:text-surface-0 truncate">{{ row.title }}</span>
                    <span class="text-sm text-surface-600 dark:text-surface-300 truncate">{{ row.detail }}</span>
                  </span>
                  <span class="flex flex-col items-end shrink-0">
                    <span class="font-bold tabular-nums" [class.amount-in]="row.positive">
                      {{ row.positive ? '+' : '−' }}{{ abs(row.entry.amount) | currency:'EUR':'symbol':'1.2-2' }}
                    </span>
                    @if (row.entry.balanceAfter !== null && row.entry.balanceAfter !== undefined) {
                      <span class="text-xs text-surface-600 dark:text-surface-300 tabular-nums">
                        {{ ls.t().saldo_balance_after }} {{ row.entry.balanceAfter | currency:'EUR':'symbol':'1.2-2' }}
                      </span>
                    }
                  </span>
                </li>
              }
            </ul>
          </section>
        }
        @if (hasMore()) {
          <div class="flex justify-center">
            <p-button [label]="ls.t().load_more" icon="pi pi-angle-down" [outlined]="true" [loading]="loading()" (onClick)="loadMore()" />
          </div>
        }
        @if (filter() !== 'all') {
          <p class="m-0 text-xs text-center text-surface-600 dark:text-surface-300">{{ ls.t().saldo_history_filtered_note }}</p>
        }
      }
    </div>
  `,
  styles: `
    .balance-card {
      background: linear-gradient(135deg, var(--p-primary-700), var(--p-primary-900));
      color: #fff;
    }
    .balance-card .negative { color: #fecaca; }
    .history-row + .history-row { border-top: 1px solid var(--p-surface-200); }
    :host-context(.dark) .history-row + .history-row { border-top-color: var(--p-surface-800); }
    .icon-bubble {
      display: inline-flex; align-items: center; justify-content: center; flex: none;
      width: 2.5rem; height: 2.5rem; border-radius: 999px; background: var(--p-surface-100); color: var(--p-surface-700);
    }
    .icon-bubble.in { background: var(--p-primary-100); color: var(--p-primary-700); }
    :host-context(.dark) .icon-bubble { background: var(--p-surface-800); color: var(--p-surface-200); }
    :host-context(.dark) .icon-bubble.in { background: color-mix(in srgb, var(--p-primary-500) 22%, var(--p-surface-900)); color: var(--p-primary-300); }
    .amount-in { color: var(--p-primary-700); }
    :host-context(.dark) .amount-in { color: var(--p-primary-300); }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class PersonalTopUpsComponent {
  private readonly history = inject(SaldoHistoryService);
  private readonly messageService = inject(MessageService);
  private readonly authService = inject(AuthService);
  readonly ls = inject(LanguageService);
  private readonly locale = inject(LOCALE_ID);

  readonly entries = signal<SaldoHistoryEntryDto[]>([]);
  readonly totalCount = signal(0);
  readonly currentSaldo = signal(0);
  readonly loading = signal(false);
  readonly filter = signal<SaldoHistoryFilter>('all');

  readonly filterOptions = computed<FilterChipOption<SaldoHistoryFilter>[]>(() => {
    const t = this.ls.t();
    return [
      { value: 'all', label: t.saldo_filter_all },
      { value: 'orders', label: t.saldo_filter_orders },
      { value: 'topups', label: t.saldo_filter_topups },
      { value: 'transfers', label: t.saldo_filter_transfers },
    ];
  });

  /** Kiosk accounts are shared devices and don't send saldo. */
  readonly canTransfer = computed(() =>
    (this.authService.currentUser()?.roles ?? []).some(r => r === 'User' || r === 'Admin' || r === 'Reviewer'));

  readonly hasMore = computed(() => this.entries().length < this.totalCount());

  readonly days = computed<HistoryDay[]>(() => {
    const days: HistoryDay[] = [];
    for (const entry of this.entries()) {
      const label = friendlyDate(entry.createdOn, 'day', this.locale);
      const row = this.toRow(entry);
      const last = days.at(-1);
      if (last?.label === label) {
        last.rows.push(row);
      } else {
        days.push({ label, rows: [row] });
      }
    }
    return days;
  });

  constructor() {
    this.load(true);
  }

  abs(value: number): number {
    return Math.abs(value);
  }

  setFilter(filter: SaldoHistoryFilter): void {
    if (filter !== this.filter()) {
      this.filter.set(filter);
      this.load(true);
    }
  }

  reload(): void {
    this.load(true);
  }

  loadMore(): void {
    this.load(false);
  }

  private load(reset: boolean): void {
    this.loading.set(true);
    const skip = reset ? 0 : this.entries().length;
    this.history.get(skip, SALDO_PAGE_SIZE, this.filter())
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: (page) => {
          this.entries.set(reset ? page.items : [...this.entries(), ...page.items]);
          this.totalCount.set(page.totalCount);
          this.currentSaldo.set(page.currentSaldo);
        },
        error: (err) => {
          console.error('Failed to load the saldo history', err);
          this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().load_failed });
        }
      });
  }

  private toRow(entry: SaldoHistoryEntryDto): HistoryRow {
    const t = this.ls.t();
    const time = formatDate(entry.createdOn, 'HH:mm', this.locale);
    const withTime = (...parts: (string | null | undefined)[]) => [time, ...parts.filter(p => !!p)].join(' · ');
    const positive = entry.amount > 0;
    switch (entry.kind) {
      case 'order':
        return {
          entry, positive, icon: 'pi-shopping-cart',
          title: `${entry.quantity ?? 1}× ${entry.productName ?? ''}`.trim(),
          detail: withTime(entry.otherUserName ? this.ls.translate('saldo_placed_by', { name: entry.otherUserName }) : null),
        };
      case 'topUp':
        return { entry, positive, icon: 'pi-wallet', title: t.saldo_kind_top_up, detail: withTime(entry.description) };
      case 'charge':
        return { entry, positive, icon: 'pi-receipt', title: entry.description || t.saldo_kind_charge, detail: withTime(entry.description ? t.saldo_kind_charge : null) };
      case 'transferIn':
        return {
          entry, positive, icon: 'pi-arrow-down-left',
          title: this.ls.translate('saldo_history_from', { name: entry.otherUserName ?? '?' }),
          detail: withTime(entry.description),
        };
      case 'transferOut':
        return {
          entry, positive, icon: 'pi-send',
          title: this.ls.translate('saldo_history_to', { name: entry.otherUserName ?? '?' }),
          detail: withTime(entry.description),
        };
      default:
        return { entry, positive, icon: 'pi-circle', title: entry.description || t.saldo_kind_other, detail: withTime() };
    }
  }
}
