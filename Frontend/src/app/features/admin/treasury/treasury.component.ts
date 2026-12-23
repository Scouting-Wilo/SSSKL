import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { SelectModule } from '@openng/optimus-ui/select';
import { SkeletonModule } from '@openng/optimus-ui/skeleton';
import { TableModule } from '@openng/optimus-ui/table';
import { TagModule } from '@openng/optimus-ui/tag';
import { LanguageService } from '../../../core/services/language.service';
import { FriendlyDatePipe } from '../../../shared/pipes/friendly-date.pipe';
import { AdminOverviewService, Treasury } from '../services/admin-overview.service';
import { treasuryCsv } from './treasury-csv';

/**
 * "Penningmeester": what members hold and owe (saldo totals, everyone below € 0, archived accounts too) and money per
 * month (orders, top-ups, charges), with a CSV for the books.
 */
@Component({
  selector: 'app-treasury',
  imports: [FormsModule, CurrencyPipe, FriendlyDatePipe, ButtonModule, CardModule, SelectModule, SkeletonModule, TableModule, TagModule],
  template: `
    <div class="flex flex-wrap justify-between items-center gap-2 mb-2">
      <h1 class="text-2xl font-bold m-0 text-surface-900 dark:text-surface-0">{{ ls.t().treasury }}</h1>
      <div class="flex flex-wrap items-center gap-2">
        <label for="treasury-months" class="sr-only">{{ ls.t().treasury_period }}</label>
        <p-select inputId="treasury-months" [options]="periods" optionLabel="label" optionValue="value"
          [ngModel]="months()" (ngModelChange)="setMonths($event)" />
        <p-button icon="pi pi-download" [label]="ls.t().treasury_export" [outlined]="true" [disabled]="!treasury()" (onClick)="export()" />
      </div>
    </div>
    <p class="mt-0 mb-4 text-surface-600 dark:text-surface-300">{{ ls.t().treasury_hint }}</p>

    @if (failed() && !treasury()) {
      <p-card>
        <div class="flex flex-col items-center gap-3 py-6 text-center" role="alert">
          <p class="m-0">{{ ls.t().treasury_load_failed }}</p>
          <p-button icon="pi pi-refresh" [label]="ls.t().refresh" [outlined]="true" (onClick)="load()" />
        </div>
      </p-card>
    } @else if (treasury(); as t) {
      <div class="grid grid-cols-1 sm:grid-cols-3 gap-4 mb-4">
        <div class="stat">
          <span class="stat-label">{{ ls.t().treasury_total_saldo }}</span>
          <span class="stat-value">{{ t.totalSaldo | currency: 'EUR' : 'symbol' : '1.2-2' : 'nl-NL' }}</span>
        </div>
        <div class="stat">
          <span class="stat-label">{{ ls.t().treasury_total_credit }}</span>
          <span class="stat-value">{{ t.totalCredit | currency: 'EUR' : 'symbol' : '1.2-2' : 'nl-NL' }}</span>
        </div>
        <div class="stat">
          <span class="stat-label">{{ ls.t().treasury_total_debt }}</span>
          <span class="stat-value" [class.text-red-600]="t.totalDebt > 0" [class.dark:text-red-400]="t.totalDebt > 0">
            {{ t.totalDebt | currency: 'EUR' : 'symbol' : '1.2-2' : 'nl-NL' }}
          </span>
        </div>
      </div>

      <div class="grid grid-cols-1 xl:grid-cols-2 gap-4">
        <p-card [header]="ls.t().treasury_months">
          <p-table class="responsive-stack-table" [value]="t.months" [tableStyle]="{ 'min-width': '100%' }">
            <ng-template #header>
              <tr>
                <th scope="col">{{ ls.t().treasury_month }}</th>
                <th scope="col" class="text-right">{{ ls.t().treasury_revenue }}</th>
                <th scope="col" class="text-right">{{ ls.t().treasury_items }}</th>
                <th scope="col" class="text-right">{{ ls.t().treasury_top_ups }}</th>
                <th scope="col" class="text-right">{{ ls.t().treasury_charges }}</th>
              </tr>
            </ng-template>
            <ng-template #body let-m>
              <tr>
                <td [attr.data-label]="ls.t().treasury_month" class="capitalize">{{ monthName(m.month) }}</td>
                <td [attr.data-label]="ls.t().treasury_revenue" class="text-right tabular-nums">{{ m.revenue | currency: 'EUR' : 'symbol' : '1.2-2' : 'nl-NL' }}</td>
                <td [attr.data-label]="ls.t().treasury_items" class="text-right tabular-nums">{{ m.items }}</td>
                <td [attr.data-label]="ls.t().treasury_top_ups" class="text-right tabular-nums">{{ m.topUps | currency: 'EUR' : 'symbol' : '1.2-2' : 'nl-NL' }}</td>
                <td [attr.data-label]="ls.t().treasury_charges" class="text-right tabular-nums">{{ m.charges | currency: 'EUR' : 'symbol' : '1.2-2' : 'nl-NL' }}</td>
              </tr>
            </ng-template>
          </p-table>
        </p-card>

        <p-card [header]="ls.t().treasury_debtors + ' (' + t.debtors.length + ')'">
          @if (t.debtors.length === 0) {
            <p class="m-0 text-muted-color">{{ ls.t().treasury_debtors_empty }}</p>
          } @else {
            <ul class="debtors">
              @for (d of t.debtors; track d.userId) {
                <li class="debtor">
                  <span class="flex-1 min-w-0">
                    <span class="font-medium">{{ d.fullName }}</span>
                    @if (d.archivedOn) {
                      <p-tag class="ml-2" severity="secondary" [value]="ls.t().treasury_archived" />
                    }
                    <span class="block text-sm text-muted-color">
                      {{ ls.t().treasury_last_order }}: {{ d.lastOrderOn ? (d.lastOrderOn | friendlyDate: 'day') : '–' }}
                    </span>
                  </span>
                  <span class="font-semibold tabular-nums text-red-600 dark:text-red-400">{{ d.saldo | currency: 'EUR' : 'symbol' : '1.2-2' : 'nl-NL' }}</span>
                </li>
              }
            </ul>
          }
        </p-card>
      </div>
    } @else {
      <div class="grid grid-cols-1 sm:grid-cols-3 gap-4" aria-hidden="true">
        <p-skeleton height="5rem" /><p-skeleton height="5rem" /><p-skeleton height="5rem" />
      </div>
    }
  `,
  styles: `
    .stat { display: flex; flex-direction: column; gap: 0.25rem; padding: 1rem 1.25rem; border-radius: var(--p-content-border-radius);
      background: var(--p-content-background); border: 1px solid var(--p-content-border-color); }
    .stat-label { font-size: 0.875rem; color: var(--p-text-muted-color); }
    .stat-value { font-size: 1.5rem; font-weight: 700; font-variant-numeric: tabular-nums; }
    .debtors { list-style: none; margin: 0; padding: 0; }
    .debtor { display: flex; align-items: center; gap: 0.75rem; padding: 0.625rem 0; border-bottom: 1px solid var(--p-content-border-color); }
    .debtor:last-child { border-bottom: none; }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class TreasuryComponent implements OnInit {
  protected readonly ls = inject(LanguageService);
  private readonly overview = inject(AdminOverviewService);

  protected readonly treasury = signal<Treasury | null>(null);
  protected readonly failed = signal(false);
  protected readonly months = signal(12);
  private request = 0;

  protected readonly periods = [6, 12, 24].map((value) => ({
    value,
    label: this.ls.t().treasury_months_count.replace('{count}', String(value)),
  }));

  ngOnInit(): void {
    this.load();
  }

  setMonths(months: number): void {
    this.months.set(months);
    this.load();
  }

  load(): void {
    const request = ++this.request;
    this.failed.set(false);
    this.overview.getTreasury(this.months()).subscribe({
      next: (treasury) => {
        if (request === this.request) this.treasury.set(treasury);
      },
      error: () => {
        if (request === this.request) this.failed.set(true);
      },
    });
  }

  /** "december 2026" for 2026-12. */
  monthName(month: string): string {
    const [year, m] = month.split('-').map(Number);
    return new Date(year, m - 1, 1).toLocaleDateString('nl-NL', { month: 'long', year: 'numeric' });
  }

  export(): void {
    const treasury = this.treasury();
    if (!treasury) return;
    const t = this.ls.t();
    const csv = treasuryCsv(treasury, {
      month: t.treasury_month, revenue: t.treasury_revenue, items: t.treasury_items, topUps: t.treasury_top_ups,
      charges: t.treasury_charges, name: t.name, saldo: t.balance, lastOrder: t.treasury_last_order, archived: t.treasury_archived,
    });
    const url = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }));
    const link = document.createElement('a');
    link.href = url;
    link.download = `penningmeester-${new Date().toISOString().slice(0, 10)}.csv`;
    link.click();
    URL.revokeObjectURL(url);
  }
}
