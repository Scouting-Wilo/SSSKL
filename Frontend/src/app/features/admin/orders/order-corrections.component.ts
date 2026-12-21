import { ChangeDetectionStrategy, Component, OnInit, inject, output, signal } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { MessageService } from '@openng/optimus-ui/api';
import { finalize } from 'rxjs';
import { OrderService } from '../../orders/services/order.service';
import { OrderCorrectionDto } from '../../../core/models/order.model';
import { LanguageService } from '../../../core/services/language.service';
import { FriendlyDatePipe } from '../../../shared/pipes/friendly-date.pipe';

/** Admins: open requests from members to take back an order, with approve (refund) and reject. */
@Component({
  selector: 'app-order-corrections',
  imports: [FriendlyDatePipe, CurrencyPipe, FormsModule, ButtonModule, CardModule, InputTextModule],
  template: `
    <p-card>
      <h2 class="text-lg font-semibold mt-0 mb-3 flex items-center gap-2">
        <i class="pi pi-flag" aria-hidden="true"></i>{{ ls.t().corrections }}
        @if (corrections().length > 0) {
          <span class="text-sm font-normal text-surface-500 dark:text-surface-400">({{ corrections().length }})</span>
        }
      </h2>
      @if (loading() && corrections().length === 0) {
        <p class="m-0 text-surface-500 dark:text-surface-400">{{ ls.t().loading }}</p>
      } @else if (corrections().length === 0) {
        <p class="m-0 text-surface-500 dark:text-surface-400">{{ ls.t().corrections_none }}</p>
      } @else {
        <ul class="list-none p-0 m-0 flex flex-col gap-3">
          @for (c of corrections(); track c.id) {
            <li class="border border-surface-200 dark:border-surface-700 rounded-xl p-4">
              <div class="flex flex-wrap justify-between gap-2">
                <div>
                  <div class="font-semibold">{{ c.userFullName }}</div>
                  <div>{{ c.amount }}× {{ c.productName }} · {{ c.paid | currency: 'EUR' }} · {{ c.orderCreatedOn | friendlyDate }}</div>
                  @if (!c.orderId) {
                    <div class="text-sm text-surface-500 dark:text-surface-400">{{ ls.t().correction_order_gone }}</div>
                  }
                </div>
                <div class="text-sm text-surface-500 dark:text-surface-400">
                  {{ ls.translate('correction_requested_on', { date: (c.createdOn | friendlyDate) }) }}
                </div>
              </div>
              <blockquote class="my-3 mx-0 pl-3 border-l-4 border-surface-300 dark:border-surface-600 whitespace-pre-line">{{ c.reason }}</blockquote>
              <label class="sr-only" [for]="'note-' + c.id">{{ ls.t().correction_note }}</label>
              <input pInputText [id]="'note-' + c.id" class="w-full mb-3" maxlength="500"
                [placeholder]="ls.t().correction_note" [ngModel]="notes()[c.id] ?? ''" (ngModelChange)="setNote(c.id, $event)" />
              <div class="flex flex-wrap gap-2 justify-end">
                <p-button [label]="ls.t().correction_reject" severity="secondary" [outlined]="true" icon="pi pi-times"
                  [disabled]="busyId() !== null" [loading]="busyId() === c.id && !approving()" (onClick)="resolve(c, false)" />
                <p-button [label]="ls.t().correction_approve" severity="success" icon="pi pi-check"
                  [disabled]="busyId() !== null" [loading]="busyId() === c.id && approving()" (onClick)="resolve(c, true)" />
              </div>
            </li>
          }
        </ul>
      }
    </p-card>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderCorrectionsComponent implements OnInit {
  private orderService = inject(OrderService);
  private messageService = inject(MessageService);
  readonly ls = inject(LanguageService);

  /** An approval deleted an order: the orders list should reload. */
  readonly resolved = output<void>();

  readonly corrections = signal<OrderCorrectionDto[]>([]);
  readonly loading = signal(false);
  readonly busyId = signal<string | null>(null);
  readonly approving = signal(false);
  readonly notes = signal<Record<string, string>>({});

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.orderService.getCorrections('Pending', 0, 50)
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: page => this.corrections.set(page.items),
        error: () => this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().load_failed })
      });
  }

  setNote(id: string, note: string): void {
    this.notes.update(n => ({ ...n, [id]: note }));
  }

  resolve(correction: OrderCorrectionDto, approve: boolean): void {
    this.busyId.set(correction.id);
    this.approving.set(approve);
    this.orderService.resolveCorrection(correction.id, approve, this.notes()[correction.id]?.trim())
      .pipe(finalize(() => this.busyId.set(null)))
      .subscribe({
        next: () => {
          this.messageService.add({
            severity: 'success',
            summary: this.ls.t().success,
            detail: approve ? this.ls.t().correction_approved_toast : this.ls.t().correction_rejected_toast
          });
          this.corrections.update(list => list.filter(c => c.id !== correction.id));
          if (approve) {
            this.resolved.emit();
          }
        },
        error: (err: HttpErrorResponse) => {
          const detail = err.status === 409 && typeof err.error?.detail === 'string' ? err.error.detail : this.ls.t().error;
          this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail });
          if (err.status === 409) {
            this.load();
          }
        }
      });
  }
}
