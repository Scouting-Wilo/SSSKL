import { ChangeDetectionStrategy, Component, computed, inject, LOCALE_ID, OnInit, signal } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { CardModule } from '@openng/optimus-ui/card';
import { SkeletonModule } from '@openng/optimus-ui/skeleton';
import { OrderService } from '../services/order.service';
import { MonthlySpendingDto } from '../../../core/models/order.model';
import { LanguageService } from '../../../core/services/language.service';

interface MonthBar {
  key: string;
  short: string;
  long: string;
  month: MonthlySpendingDto;
  /** Bar height in percent of the highest month. */
  height: number;
}

/** What the signed-in user spent per month over the last year: a bar per month, tap one for its products. */
@Component({
  selector: 'app-monthly-spending',
  imports: [CardModule, SkeletonModule, CurrencyPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <p-card>
      <div class="flex flex-wrap items-baseline justify-between gap-2 mb-4">
        <h2 class="text-lg font-semibold m-0 text-surface-900 dark:text-surface-0">{{ ls.t().monthly_spending }}</h2>
        @if (bars().length) {
          <span class="text-sm text-surface-600 dark:text-surface-300">
            {{ ls.t().monthly_spending_year_total }}
            <span class="font-semibold tabular-nums">{{ yearTotal() | currency: 'EUR' }}</span>
          </span>
        }
      </div>

      @if (loading()) {
        <p-skeleton height="9rem" borderRadius="0.75rem" />
      } @else if (error()) {
        <p class="m-0 text-surface-600 dark:text-surface-300">{{ ls.t().load_failed }}</p>
      } @else {
        <div class="chart" role="group" [attr.aria-label]="ls.t().monthly_spending">
          @for (bar of bars(); track bar.key) {
            <button
              type="button"
              class="bar-col"
              [attr.aria-pressed]="selected()?.key === bar.key"
              [attr.aria-label]="bar.long + ': ' + (bar.month.total | currency: 'EUR')"
              (click)="selectedKey.set(bar.key)"
            >
              <span class="bar-track" aria-hidden="true">
                <span class="bar" [style.height.%]="bar.height"></span>
              </span>
              <span class="bar-label" aria-hidden="true">{{ bar.short }}</span>
            </button>
          }
        </div>

        @if (selected(); as s) {
          <div class="mt-4 pt-4 border-t border-surface-200 dark:border-surface-700" aria-live="polite">
            <div class="flex items-baseline justify-between gap-2 mb-2">
              <h3 class="m-0 text-base font-semibold capitalize">{{ s.long }}</h3>
              <span class="font-semibold tabular-nums text-primary">{{ s.month.total | currency: 'EUR' }}</span>
            </div>
            @if (s.month.products.length) {
              <ul class="list-none m-0 p-0 flex flex-col gap-1">
                @for (p of s.month.products; track p.productName) {
                  <li class="flex justify-between gap-2 text-sm">
                    <span class="min-w-0 truncate">{{ p.amount }}× {{ p.productName }}</span>
                    <span class="tabular-nums text-surface-600 dark:text-surface-300">{{ p.total | currency: 'EUR' }}</span>
                  </li>
                }
              </ul>
            } @else {
              <p class="m-0 text-sm text-surface-600 dark:text-surface-300">{{ ls.t().monthly_spending_none }}</p>
            }
          </div>
        }
      }
    </p-card>
  `,
  styles: [`
    .chart { display: grid; grid-auto-flow: column; grid-auto-columns: minmax(0, 1fr); gap: .25rem; height: 9rem; }
    .bar-col {
      display: flex; flex-direction: column; align-items: stretch; gap: .25rem; min-width: 0;
      padding: 0; border: 0; background: none; cursor: pointer; border-radius: .5rem;
    }
    .bar-col:focus-visible { outline: 2px solid var(--p-primary-500); outline-offset: 2px; }
    .bar-track { flex: 1; display: flex; align-items: flex-end; justify-content: center; }
    .bar {
      width: min(100%, 1.75rem); min-height: 2px; border-radius: .375rem .375rem .125rem .125rem;
      background: var(--p-primary-200); transition: height .3s, background-color .15s;
    }
    :host-context(.dark) .bar { background: color-mix(in srgb, var(--p-primary-400) 45%, var(--p-surface-800)); }
    .bar-col[aria-pressed='true'] .bar { background: var(--p-primary-600); }
    :host-context(.dark) .bar-col[aria-pressed='true'] .bar { background: var(--p-primary-400); }
    .bar-label { font-size: .6875rem; text-align: center; color: var(--p-surface-600); text-transform: capitalize; }
    :host-context(.dark) .bar-label { color: var(--p-surface-300); }
  `],
})
export class MonthlySpendingComponent implements OnInit {
  private readonly orderService = inject(OrderService);
  private readonly locale = inject(LOCALE_ID);
  readonly ls = inject(LanguageService);

  readonly loading = signal(true);
  readonly error = signal(false);
  readonly months = signal<MonthlySpendingDto[]>([]);
  readonly selectedKey = signal<string | null>(null);

  readonly bars = computed<MonthBar[]>(() => {
    const months = this.months();
    const max = Math.max(0, ...months.map(m => m.total));
    const short = new Intl.DateTimeFormat(this.locale, { month: 'short' });
    const long = new Intl.DateTimeFormat(this.locale, { month: 'long', year: 'numeric' });
    return months.map(m => {
      const date = new Date(m.year, m.month - 1, 1);
      return {
        key: `${m.year}-${m.month}`,
        short: short.format(date).replace('.', ''),
        long: long.format(date),
        month: m,
        height: max > 0 ? (m.total / max) * 100 : 0,
      };
    });
  });

  readonly selected = computed(() => {
    const bars = this.bars();
    return bars.find(b => b.key === this.selectedKey()) ?? bars.at(-1) ?? null;
  });

  readonly yearTotal = computed(() => this.months().reduce((sum, m) => sum + m.total, 0));

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set(false);
    this.orderService.getMonthlySpending(12).subscribe({
      next: months => {
        this.months.set(months);
        this.loading.set(false);
      },
      error: () => {
        this.error.set(true);
        this.loading.set(false);
      },
    });
  }
}
