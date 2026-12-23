import { Component, ChangeDetectionStrategy, LOCALE_ID, computed, inject, signal } from '@angular/core';
import { CurrencyPipe, NgTemplateOutlet, formatDate } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { ButtonModule } from '@openng/optimus-ui/button';
import { SkeletonModule } from '@openng/optimus-ui/skeleton';
import { DialogModule } from '@openng/optimus-ui/dialog';
import { TagModule } from '@openng/optimus-ui/tag';
import { TextareaModule } from '@openng/optimus-ui/textarea';
import { ConfirmDialogModule } from '@openng/optimus-ui/confirmdialog';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { finalize, map } from 'rxjs';
import { OrderService } from '../orders/services/order.service';
import { TopUpInstructionsComponent } from './top-up-instructions.component';
import { LoadErrorComponent } from '../../shared/components/load-error/load-error.component';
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
  /** An order you can still delete or ask a correction for: tapping it opens the actions sheet. */
  actionable: boolean;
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
  imports: [RouterLink, ReactiveFormsModule, ButtonModule, SkeletonModule, DialogModule, TagModule, TextareaModule, ConfirmDialogModule,
    CurrencyPipe, NgTemplateOutlet, FilterChipsComponent, TopUpInstructionsComponent, LoadErrorComponent],
  providers: [ConfirmationService],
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

      <section class="balance-card rounded-2xl p-5 flex items-center justify-between gap-4" [class.balance-negative]="currentSaldo() < 0" aria-labelledby="saldo-now">
        <div>
          <h2 id="saldo-now" class="m-0 text-sm font-semibold uppercase tracking-wider opacity-80">{{ ls.t().saldo_current }}</h2>
          <p class="m-0 mt-1 text-4xl font-bold tabular-nums">
            {{ currentSaldo() | currency:'EUR':'symbol':'1.2-2' }}
          </p>
        </div>
        <i class="pi pi-wallet text-4xl opacity-60" aria-hidden="true"></i>
      </section>

      <app-top-up-instructions [expanded]="openInstructions() || currentSaldo() < 0" />

      <app-filter-chips [options]="filterOptions()" [label]="ls.t().saldo_history_filter" [value]="filter()" (valueChange)="setFilter($event)" />

      @if (loading() && entries().length === 0) {
        <div class="flex flex-col gap-3" aria-busy="true" [attr.aria-label]="ls.t().loading">
          @for (i of [1, 2, 3, 4, 5]; track i) { <p-skeleton height="3.75rem" borderRadius="0.875rem" /> }
        </div>
      } @else if (loadError() && entries().length === 0) {
        <app-load-error [retrying]="loading()" (retry)="reload()" />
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
                <li class="history-row">
                  <ng-template #rowContent>
                  <span class="icon-bubble" [class.in]="row.positive" aria-hidden="true"><i [class]="'pi ' + row.icon"></i></span>
                  <span class="flex flex-col min-w-0 flex-1">
                    <span class="font-semibold text-surface-900 dark:text-surface-0 truncate" [class.line-through]="row.entry.refunded">{{ row.title }}</span>
                    <span class="text-sm text-surface-600 dark:text-surface-300 truncate">{{ row.detail }}</span>
                  </span>
                  @if (row.entry.refunded) {
                    <p-tag severity="secondary" [value]="ls.t().saldo_refunded" />
                  } @else if (row.entry.correctionStatus === 'Pending') {
                    <p-tag severity="info" icon="pi pi-clock" [value]="ls.t().correction_pending" />
                  }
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
                  </ng-template>
                  @if (row.actionable) {
                    <button type="button" class="row-inner row-button" [attr.aria-label]="ls.translate('saldo_row_open', { title: row.title })"
                      aria-haspopup="dialog" (click)="openActions(row)">
                      <ng-container [ngTemplateOutlet]="rowContent" />
                      <i class="pi pi-angle-right text-surface-500" aria-hidden="true"></i>
                    </button>
                  } @else {
                    <div class="row-inner"><ng-container [ngTemplateOutlet]="rowContent" /></div>
                  }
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

    <p-confirm-dialog />
    <p-dialog [header]="ls.t().saldo_order_actions" [modal]="true" [visible]="!!actionRow()" (visibleChange)="!$event && closeActions()"
      [style]="{ width: '28rem' }" [breakpoints]="{ '640px': '100vw' }" position="bottom" [draggable]="false" [dismissableMask]="true">
      @if (actionRow(); as row) {
        <p class="m-0 font-semibold text-surface-900 dark:text-surface-0">{{ row.title }}</p>
        <p class="mt-1 mb-4 text-sm text-surface-600 dark:text-surface-300">{{ sheetWhen(row) }}</p>
        @if (row.entry.canDelete) {
          <p class="mt-0 text-sm">{{ ls.t().saldo_order_delete_hint }}</p>
          <p-button [label]="ls.t().delete" icon="pi pi-trash" severity="danger" [loading]="deleting()" (onClick)="confirmDelete(row)" styleClass="w-full" />
        } @else if (!row.entry.correctionStatus || row.entry.correctionStatus === 'Rejected') {
          <p class="mt-0 text-sm">{{ ls.t().saldo_order_correction_hint }}</p>
          <label for="saldo-correction-reason" class="block mb-2 font-medium">{{ ls.t().correction_reason }}</label>
          <textarea pTextarea id="saldo-correction-reason" [formControl]="correctionReason" [rows]="3" [autoResize]="true" maxlength="500"
            class="w-full" [attr.aria-invalid]="correctionReason.invalid && correctionReason.touched"
            aria-describedby="saldo-correction-reason-error"></textarea>
          @if (correctionReason.invalid && correctionReason.touched) {
            <small id="saldo-correction-reason-error" class="text-red-600 dark:text-red-400">{{ ls.t().correction_reason_required }}</small>
          }
          <p-button [label]="ls.t().correction_send" icon="pi pi-send" [loading]="sendingCorrection()" (onClick)="sendCorrection(row)" styleClass="w-full mt-3" />
        } @else {
          <p class="m-0 text-sm">{{ ls.t().saldo_order_no_actions }}</p>
        }
      }
    </p-dialog>
  `,
  styles: `
    .balance-card {
      background: linear-gradient(135deg, var(--p-primary-700), var(--p-primary-900));
      color: #fff;
    }
    /* Below zero the card turns red (white text keeps AA contrast on both shades). */
    .balance-card.balance-negative { background: linear-gradient(135deg, var(--p-red-600), var(--p-red-800)); }
    .history-row + .history-row { border-top: 1px solid var(--p-surface-200); }
    .row-inner { display: flex; align-items: center; gap: .75rem; width: 100%; padding: .75rem 1rem; }
    .row-button { background: none; border: 0; font: inherit; color: inherit; text-align: left; cursor: pointer; }
    .row-button:hover { background: var(--p-surface-50); }
    :host-context(.dark) .row-button:hover { background: var(--p-surface-800); }
    .row-button:focus-visible { outline: 2px solid var(--p-primary-500); outline-offset: -2px; }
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
  private readonly orderService = inject(OrderService);
  private readonly confirmationService = inject(ConfirmationService);

  /** Opened from a low-saldo push or the POS (?opwaarderen=1): show how to top up right away. */
  readonly openInstructions = toSignal(inject(ActivatedRoute).queryParamMap.pipe(map(params => params.has('opwaarderen'))), { initialValue: false });

  /** The order line whose actions sheet is open. */
  readonly actionRow = signal<HistoryRow | null>(null);
  readonly deleting = signal(false);
  readonly sendingCorrection = signal(false);
  readonly correctionReason = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.maxLength(500), Validators.pattern(/\S/)]
  });

  readonly entries = signal<SaldoHistoryEntryDto[]>([]);
  readonly totalCount = signal(0);
  readonly currentSaldo = signal(0);
  readonly loading = signal(false);
  /** The last load failed: shown instead of "no history" while nothing is loaded. */
  readonly loadError = signal(false);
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
    (this.authService.currentUser()?.roles ?? []).some(r => r === 'User' || r === 'Admin' || r === 'Reviewer')
    && !(this.authService.currentUser()?.disabledFeatures ?? []).includes('saldoTransfers'));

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

  /** The sheet stands apart from its day heading: give the day too ("Gisteren, 21:15"). */
  sheetWhen(row: HistoryRow): string {
    return friendlyDate(row.entry.createdOn, 'dateTime', this.locale);
  }

  openActions(row: HistoryRow): void {
    this.correctionReason.reset('');
    this.actionRow.set(row);
  }

  closeActions(): void {
    this.actionRow.set(null);
  }

  confirmDelete(row: HistoryRow): void {
    this.confirmationService.confirm({
      message: this.ls.translate('confirm_delete_order', { product: row.entry.productName ?? '' }),
      header: this.ls.t().confirm_delete_title,
      icon: 'pi pi-exclamation-triangle',
      acceptButtonStyleClass: 'p-button-danger',
      accept: () => this.deleteOrder(row),
    });
  }

  sendCorrection(row: HistoryRow): void {
    if (this.correctionReason.invalid) {
      this.correctionReason.markAsTouched();
      return;
    }
    this.sendingCorrection.set(true);
    this.orderService.requestCorrection(row.entry.id, this.correctionReason.value.trim())
      .pipe(finalize(() => this.sendingCorrection.set(false)))
      .subscribe({
        next: () => {
          this.messageService.add({ severity: 'success', summary: this.ls.t().success, detail: this.ls.t().correction_sent });
          this.entries.update(list => list.map(e => e === row.entry ? { ...e, correctionStatus: 'Pending' as const } : e));
          this.closeActions();
        },
        error: (err) => {
          console.error('Failed to request a correction', err);
          const detail = err?.status === 409 && typeof err.error?.detail === 'string' ? err.error.detail : this.ls.t().error;
          this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail });
        }
      });
  }

  private deleteOrder(row: HistoryRow): void {
    this.deleting.set(true);
    this.orderService.deleteOrder(row.entry.id)
      .pipe(finalize(() => this.deleting.set(false)))
      .subscribe({
        next: () => {
          this.messageService.add({ severity: 'success', summary: this.ls.t().success, detail: this.ls.t().order_deleted });
          this.closeActions();
          this.authService.refreshCurrentUser();
          this.load(true);
        },
        error: (err) => {
          console.error('Failed to delete the order', err);
          this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().error });
        }
      });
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
          this.loadError.set(false);
        },
        error: (err) => {
          console.error('Failed to load the saldo history', err);
          if (reset) this.entries.set([]);
          this.loadError.set(true);
          // With lines already shown (load more), a toast is enough; an empty list shows the error itself.
          if (!reset) this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().load_failed });
        }
      });
  }

  private toRow(entry: SaldoHistoryEntryDto): HistoryRow {
    const t = this.ls.t();
    const time = formatDate(entry.createdOn, 'HH:mm', this.locale);
    const withTime = (...parts: (string | null | undefined)[]) => [time, ...parts.filter(p => !!p)].join(' · ');
    const positive = entry.amount > 0;
    const product = `${entry.quantity ?? 1}× ${entry.productName ?? ''}`.trim();
    const actionable = false;
    switch (entry.kind) {
      case 'order':
        return {
          entry, positive, icon: 'pi-shopping-cart', title: product,
          detail: withTime(entry.otherUserName ? this.ls.translate('saldo_placed_by', { name: entry.otherUserName }) : null),
          // Older APIs send no canDelete: then the line can't be acted on here.
          actionable: !entry.refunded && entry.canDelete !== undefined && entry.canDelete !== null,
        };
      case 'refund':
        return { entry, positive, actionable, icon: 'pi-replay', title: this.ls.translate('saldo_kind_refund', { product }), detail: withTime(entry.description) };
      case 'topUp':
        return { entry, positive, actionable, icon: 'pi-wallet', title: t.saldo_kind_top_up, detail: withTime(entry.description) };
      case 'charge':
        return { entry, positive, actionable, icon: 'pi-receipt', title: entry.description || t.saldo_kind_charge, detail: withTime(entry.description ? t.saldo_kind_charge : null) };
      case 'transferIn':
        return {
          entry, positive, actionable, icon: 'pi-arrow-down-left',
          title: this.ls.translate('saldo_history_from', { name: entry.otherUserName ?? '?' }),
          detail: withTime(entry.description),
        };
      case 'transferOut':
        return {
          entry, positive, actionable, icon: 'pi-send',
          title: this.ls.translate('saldo_history_to', { name: entry.otherUserName ?? '?' }),
          detail: withTime(entry.description),
        };
      default:
        return { entry, positive, actionable, icon: 'pi-circle', title: entry.description || t.saldo_kind_other, detail: withTime() };
    }
  }
}
