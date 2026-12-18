import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal, viewChild } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { InputNumberModule } from '@openng/optimus-ui/inputnumber';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { SelectModule } from '@openng/optimus-ui/select';
import { Table, TableLazyLoadEvent, TableModule } from '@openng/optimus-ui/table';
import { MessageService } from '@openng/optimus-ui/api';
import { AuthService } from '../../core/auth/auth.service';
import { SaldoTransferDto, SaldoTransferRecipientDto } from '../../core/models/saldo-transfer.model';
import { LanguageService } from '../../core/services/language.service';
import { newRequestId } from '../../shared/utils/request-id';
import { SaldoTransferService } from './services/saldo-transfer.service';
import { FriendlyDatePipe } from '../../shared/pipes/friendly-date.pipe';

/** Limits the API enforces too (SaldoTransferCreateDtoValidator). */
export const MAX_TRANSFER_AMOUNT = 1000;
export const MAX_TRANSFER_MESSAGE = 100;

/** The most you can send: your saldo (a transfer never takes you below € 0), capped at the API's maximum. */
export function maxSendable(saldo: number | null | undefined): number {
  return Math.max(0, Math.min(saldo ?? 0, MAX_TRANSFER_AMOUNT));
}

/**
 * "Saldo overmaken": send part of your saldo to another member, with an optional note, and see what you sent and
 * received. Unlike orders a transfer can't take you below zero; the API checks that atomically, this page only
 * helps by capping the amount.
 */
@Component({
  selector: 'app-saldo-transfer',
  imports: [FriendlyDatePipe, ReactiveFormsModule, CurrencyPipe, RouterLink, ButtonModule, CardModule, InputNumberModule, InputTextModule,
    SelectModule, TableModule],
  template: `
    <div class="flex flex-wrap justify-between items-center gap-2 mb-4">
      <h1 class="text-2xl font-bold m-0 text-surface-900 dark:text-surface-0">{{ ls.t().saldo_transfer }}</h1>
      <p-button icon="pi pi-wallet" [label]="ls.t().my_saldo" [text]="true" routerLink="/orders/saldo"></p-button>
    </div>
    <p class="mt-0 mb-4 text-surface-600 dark:text-surface-300">{{ ls.t().saldo_transfer_hint }}</p>

    <div class="grid grid-cols-1 lg:grid-cols-2 gap-4">
      <p-card>
        <p class="m-0 mb-4 text-lg">
          {{ ls.t().saldo_transfer_your_saldo }}
          <strong class="tabular-nums" [class.text-red-600]="saldo() < 0">{{ formatMoney(saldo()) }}</strong>
        </p>

        @if (readOnly()) {
          <p class="m-0 text-surface-600 dark:text-surface-300" role="status">{{ ls.t().saldo_transfer_read_only }}</p>
        } @else if (maxAmount() <= 0) {
          <p class="m-0 text-surface-600 dark:text-surface-300" role="status">{{ ls.t().saldo_transfer_no_saldo }}</p>
        } @else if (confirming(); as c) {
          <div class="rounded-xl p-4 bg-surface-100 dark:bg-surface-800" role="alertdialog" aria-labelledby="transfer-confirm-title">
            <p id="transfer-confirm-title" class="m-0 mb-1 font-semibold">
              {{ ls.translate('saldo_transfer_confirm', { amount: formatMoney(c.amount), name: c.recipientName }) }}
            </p>
            @if (c.message) {
              <p class="m-0 mb-1 text-surface-600 dark:text-surface-300">"{{ c.message }}"</p>
            }
            <p class="m-0 mb-3 text-sm text-surface-600 dark:text-surface-300">
              {{ ls.translate('saldo_transfer_after', { saldo: formatMoney(saldo() - c.amount) }) }}
            </p>
            <div class="flex flex-wrap gap-2 justify-end">
              <p-button [label]="ls.t().cancel" icon="pi pi-times" [text]="true" severity="secondary" [disabled]="sending()"
                (onClick)="confirming.set(null)"></p-button>
              <p-button [label]="ls.t().saldo_transfer_send" icon="pi pi-send" [loading]="sending()" (onClick)="send()"></p-button>
            </div>
          </div>
        } @else {
          <form [formGroup]="form" class="flex flex-col gap-4" (ngSubmit)="review()">
            <div class="flex flex-col gap-2">
              <label for="transfer-recipient">{{ ls.t().saldo_transfer_to }}</label>
              <p-select inputId="transfer-recipient" formControlName="recipientId" [options]="recipients()" optionLabel="fullName"
                optionValue="id" [filter]="true" filterBy="fullName" [placeholder]="ls.t().saldo_transfer_choose"
                [loading]="loadingRecipients()" [emptyFilterMessage]="ls.t().no_people_found" class="w-full" appendTo="body"></p-select>
            </div>
            <div class="flex flex-col gap-2">
              <label for="transfer-amount">{{ ls.t().amount }}</label>
              <p-input-number inputId="transfer-amount" formControlName="amount" mode="currency" currency="EUR" locale="nl-NL"
                [min]="0" [max]="maxAmount()" class="w-full" aria-describedby="transfer-amount-hint"></p-input-number>
              <small id="transfer-amount-hint" class="text-surface-600 dark:text-surface-300">
                {{ ls.translate('saldo_transfer_max', { amount: formatMoney(maxAmount()) }) }}
              </small>
            </div>
            <div class="flex flex-col gap-2">
              <label for="transfer-message">{{ ls.t().saldo_transfer_message }}</label>
              <input pInputText id="transfer-message" formControlName="message" [maxlength]="maxMessage"
                [placeholder]="ls.t().saldo_transfer_message_placeholder" class="w-full" />
            </div>
            <p-button type="submit" icon="pi pi-arrow-right" [label]="ls.t().saldo_transfer_next" [disabled]="!canReview()"></p-button>
          </form>
        }
      </p-card>

      <p-card>
        <h2 class="text-lg font-bold m-0 mb-3">{{ ls.t().saldo_transfer_history }}</h2>
        <p-table #dt [value]="transfers()" [lazy]="true" (onLazyLoad)="loadHistory($event)" [paginator]="totalRecords() > 10"
          [rows]="10" [totalRecords]="totalRecords()" [loading]="loadingHistory()">
          <ng-template #header>
            <tr>
              <th>{{ ls.t().date }}</th>
              <th>{{ ls.t().saldo_transfer_with }}</th>
              <th class="text-right">{{ ls.t().amount }}</th>
            </tr>
          </ng-template>
          <ng-template #body let-t>
            <tr>
              <td class="whitespace-nowrap">{{ t.createdOn | friendlyDate }}</td>
              <td>
                {{ ls.translate(t.incoming ? 'saldo_transfer_from_name' : 'saldo_transfer_to_name', { name: t.incoming ? t.senderName : t.recipientName }) }}
                @if (t.message) {
                  <span class="block text-sm text-surface-600 dark:text-surface-300">{{ t.message }}</span>
                }
              </td>
              <td class="text-right font-medium tabular-nums whitespace-nowrap" [class.text-primary]="t.incoming">
                {{ t.incoming ? '+' : '−' }}{{ t.amount | currency:'EUR' }}
              </td>
            </tr>
          </ng-template>
          <ng-template #emptymessage>
            <tr>
              <td colspan="3" class="text-center p-6 text-surface-500">{{ ls.t().saldo_transfer_none }}</td>
            </tr>
          </ng-template>
        </p-table>
      </p-card>
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class SaldoTransferComponent implements OnInit {
  private readonly service = inject(SaldoTransferService);
  private readonly authService = inject(AuthService);
  private readonly messageService = inject(MessageService);
  private readonly route = inject(ActivatedRoute);
  private readonly fb = inject(FormBuilder);
  readonly ls = inject(LanguageService);

  readonly maxMessage = MAX_TRANSFER_MESSAGE;
  readonly dt = viewChild<Table>('dt');

  readonly form = this.fb.group({
    recipientId: this.fb.control<string | null>(null, Validators.required),
    amount: this.fb.control<number | null>(null, [Validators.required, Validators.min(0.01)]),
    message: this.fb.nonNullable.control('', Validators.maxLength(MAX_TRANSFER_MESSAGE)),
  });
  private readonly formValue = toSignal(this.form.valueChanges, { initialValue: this.form.value });
  private readonly formStatus = toSignal(this.form.statusChanges, { initialValue: this.form.status });

  readonly recipients = signal<SaldoTransferRecipientDto[]>([]);
  readonly loadingRecipients = signal(true);
  readonly transfers = signal<SaldoTransferDto[]>([]);
  readonly totalRecords = signal(0);
  readonly loadingHistory = signal(false);
  readonly sending = signal(false);
  /** The checked transfer waiting for "Versturen"; its key is reused when the same transfer is sent again. */
  readonly confirming = signal<{ recipientId: string; recipientName: string; amount: number; message: string | null; key: string } | null>(null);

  readonly saldo = computed(() => this.authService.currentUser()?.saldo ?? 0);
  readonly readOnly = computed(() => !!this.authService.currentUser()?.readOnly);
  readonly maxAmount = computed(() => maxSendable(this.saldo()));
  readonly canReview = computed(() => {
    const amount = this.formValue().amount ?? 0;
    return this.formStatus() === 'VALID' && amount > 0 && amount <= this.maxAmount();
  });

  ngOnInit(): void {
    this.service.getRecipients()
      .pipe(finalize(() => this.loadingRecipients.set(false)))
      .subscribe({
        next: recipients => {
          this.recipients.set(recipients);
          // ?to=<userId> picks the recipient, e.g. from a member's profile.
          const to = this.route.snapshot.queryParamMap.get('to');
          if (to && recipients.some(r => r.id === to)) this.form.controls.recipientId.setValue(to);
        },
        error: () => this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().load_failed }),
      });
  }

  loadHistory(event?: TableLazyLoadEvent): void {
    this.loadingHistory.set(true);
    this.service.getPersonal(event?.first ?? 0, event?.rows ?? 10)
      .pipe(finalize(() => this.loadingHistory.set(false)))
      .subscribe({
        next: page => {
          this.transfers.set(page.items ?? []);
          this.totalRecords.set(page.totalCount ?? 0);
        },
        error: () => this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().load_failed }),
      });
  }

  /** Shows the check step ("Stuur € 5,00 naar Anna?") before anything is sent. */
  review(): void {
    if (!this.canReview()) return;
    const { recipientId, amount, message } = this.form.getRawValue();
    const recipient = this.recipients().find(r => r.id === recipientId);
    if (!recipient || !amount) return;
    const trimmed = message.trim() || null;
    const previous = this.confirming();
    const same = previous && previous.recipientId === recipient.id && previous.amount === amount && previous.message === trimmed;
    this.confirming.set({
      recipientId: recipient.id,
      recipientName: recipient.fullName,
      amount,
      message: trimmed,
      key: same ? previous.key : newRequestId(),
    });
  }

  send(): void {
    const c = this.confirming();
    if (!c || this.sending()) return;
    this.sending.set(true);
    this.service.send({ recipientId: c.recipientId, amount: c.amount, message: c.message }, c.key)
      .pipe(finalize(() => this.sending.set(false)))
      .subscribe({
        next: () => {
          this.messageService.add({
            severity: 'success',
            summary: this.ls.t().success,
            detail: this.ls.translate('saldo_transfer_sent', { amount: this.formatMoney(c.amount), name: c.recipientName }),
          });
          this.authService.patchCurrentUser({ saldo: this.saldo() - c.amount });
          this.authService.refreshCurrentUser();
          this.confirming.set(null);
          this.form.reset({ recipientId: null, amount: null, message: '' });
          this.refreshHistory();
        },
        error: (err: HttpErrorResponse) => {
          // A 4xx is final for this transfer: go back to the form. Without an answer keep the check step (and its
          // key), so "Versturen" again can't send it twice.
          if (err.status >= 400 && err.status < 500) {
            this.confirming.set(null);
            if (err.status === 409) this.authService.refreshCurrentUser();
          }
          const detail = typeof err.error?.detail === 'string' ? err.error.detail
            : typeof err.error === 'string' && err.error ? err.error
            : this.ls.t().saldo_transfer_failed;
          this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail });
        },
      });
  }

  formatMoney(amount: number): string {
    return new Intl.NumberFormat('nl-NL', { style: 'currency', currency: 'EUR' }).format(amount);
  }

  private refreshHistory(): void {
    const table = this.dt();
    if (table) table.onLazyLoad.emit(table.createLazyLoadMetadata());
    else this.loadHistory();
  }
}
