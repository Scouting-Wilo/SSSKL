import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { finalize } from 'rxjs';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { ConfirmDialogModule } from '@openng/optimus-ui/confirmdialog';
import { DialogModule } from '@openng/optimus-ui/dialog';
import { InputNumberModule } from '@openng/optimus-ui/inputnumber';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { MessageModule } from '@openng/optimus-ui/message';
import { RadioButtonModule } from '@openng/optimus-ui/radiobutton';
import { TagModule } from '@openng/optimus-ui/tag';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { LanguageService } from '../../../core/services/language.service';
import {
  PaymentRequestMember,
  PaymentRequestResultItem,
} from '../../../core/models/payment-request.model';
import { PaymentRequestService } from '../services/payment-request.service';
import { FilterChipOption, FilterChipsComponent } from '../../../shared/components/filter-chips/filter-chips.component';
import { FriendlyDatePipe } from '../../../shared/pipes/friendly-date.pipe';
import { formatPhoneNumber, normalizePhoneNumber, phoneNumberValidator } from '../../../shared/utils/phone-number';

/** Limits the API enforces too (SendPaymentRequestsHandler). */
export const MAX_REQUEST_AMOUNT = 1000;
export const MAX_REQUEST_MEMBERS = 250;

export type PaymentRequestFilter = 'negative' | 'noPhone' | 'all';
type AmountMode = 'owed' | 'fixed';

/** Who the list shows for a filter. */
export function matchesFilter(member: PaymentRequestMember, filter: PaymentRequestFilter): boolean {
  switch (filter) {
    case 'negative':
      return member.saldo < 0;
    case 'noPhone':
      return !member.phoneNumber;
    default:
      return true;
  }
}

/**
 * "Betaalverzoeken": admins pick members (by default those with a negative saldo) and SSSKL sends each a WhatsApp
 * message from the club's WhatsApp Business number, asking what they are short or a fixed amount. Phone numbers can
 * be filled in right here.
 */
@Component({
  selector: 'app-payment-requests',
  imports: [
    ReactiveFormsModule,
    CurrencyPipe,
    FriendlyDatePipe,
    ButtonModule,
    CardModule,
    ConfirmDialogModule,
    DialogModule,
    InputNumberModule,
    InputTextModule,
    MessageModule,
    RadioButtonModule,
    TagModule,
    FilterChipsComponent,
  ],
  providers: [ConfirmationService],
  template: `
    <p-confirm-dialog></p-confirm-dialog>
    <div class="flex flex-wrap justify-between items-center gap-2 mb-4">
      <h1 class="text-2xl font-bold m-0 text-surface-900 dark:text-surface-0">{{ ls.t().payment_requests }}</h1>
      <p-button icon="pi pi-refresh" [rounded]="true" (onClick)="load()" [ariaLabel]="ls.t().refresh"></p-button>
    </div>
    <p class="mt-0 mb-4 text-surface-600 dark:text-surface-300">{{ ls.t().payment_requests_hint }}</p>

    @if (!loading() && !configured()) {
      <p-message severity="warn" class="block mb-4">{{ ls.t().payment_requests_not_configured }}</p-message>
    }

    <div class="grid grid-cols-1 lg:grid-cols-3 gap-4">
      <p-card class="lg:col-span-2">
        <app-filter-chips [options]="filterOptions()" [label]="ls.t().payment_requests_filter_label" [value]="filter()"
          (valueChange)="filter.set($event)" />
        <div class="flex flex-wrap items-center gap-2 my-3">
          <label for="pr-search" class="sr-only">{{ ls.t().search_people }}</label>
          <input pInputText id="pr-search" type="search" [formControl]="searchControl" [placeholder]="ls.t().search_people"
            class="flex-1 min-w-48" />
          <p-button icon="pi pi-check-square" [label]="ls.t().payment_requests_select_visible" [outlined]="true"
            [disabled]="selectableVisible().length === 0" (onClick)="selectVisible()"></p-button>
          <p-button icon="pi pi-times" [label]="ls.t().charge_clear_selection" [text]="true" severity="secondary"
            [disabled]="selectedIds().size === 0" (onClick)="selectedIds.set(emptySet)"></p-button>
        </div>

        @if (loading()) {
          <p class="m-0 text-surface-500">{{ ls.t().loading }}</p>
        } @else {
          <ul class="list-none m-0 p-0 flex flex-col gap-1" [attr.aria-label]="ls.t().payment_requests">
            @for (member of visibleMembers(); track member.userId) {
              <li class="flex items-center gap-3 rounded-lg px-2 py-2 min-h-11 hover:bg-surface-100 dark:hover:bg-surface-800">
                <input type="checkbox" class="w-5 h-5 shrink-0" [id]="'pr-' + member.userId"
                  [checked]="selectedIds().has(member.userId)" [disabled]="!member.phoneNumber"
                  (change)="toggle(member.userId)" />
                <label class="flex-1 min-w-0 cursor-pointer" [for]="'pr-' + member.userId">
                  <span class="block truncate font-medium">{{ member.fullName }}</span>
                  <span class="block text-sm text-surface-600 dark:text-surface-300">
                    @if (member.phoneNumber) {
                      {{ formatPhone(member.phoneNumber) }}
                    } @else {
                      <p-tag severity="secondary" [value]="ls.t().payment_requests_no_phone" />
                    }
                    @if (member.lastRequestedOn) {
                      · {{ ls.translate('payment_requests_last_requested', { date: (member.lastRequestedOn | friendlyDate) ?? '' }) }}
                    }
                  </span>
                </label>
                <span [class]="member.saldo < 0 ? 'tabular-nums text-sm text-red-600 dark:text-red-400' : 'tabular-nums text-sm'">
                  {{ member.saldo | currency:'EUR' }}
                </span>
                <p-button [icon]="member.phoneNumber ? 'pi pi-pencil' : 'pi pi-plus'" [rounded]="true" [text]="true"
                  severity="secondary"
                  [ariaLabel]="member.phoneNumber ? ls.translate('payment_requests_edit_phone', { name: member.fullName }) : ls.t().payment_requests_add_phone + ': ' + member.fullName"
                  (onClick)="openPhoneDialog(member)"></p-button>
              </li>
            } @empty {
              <li class="py-4 text-center text-surface-500">{{ ls.t().payment_requests_none }}</li>
            }
          </ul>
        }
      </p-card>

      <p-card>
        <fieldset class="border-0 p-0 m-0 flex flex-col gap-3">
          <legend class="font-semibold mb-2">{{ ls.t().payment_requests_amount_mode }}</legend>
          <label class="flex items-center gap-2 cursor-pointer">
            <p-radiobutton inputId="pr-owed" value="owed" [formControl]="amountModeControl" />
            {{ ls.t().payment_requests_amount_owed }}
          </label>
          <label class="flex items-center gap-2 cursor-pointer">
            <p-radiobutton inputId="pr-fixed" value="fixed" [formControl]="amountModeControl" />
            {{ ls.t().payment_requests_amount_fixed }}
          </label>
          @if (amountMode() === 'fixed') {
            <div class="flex flex-col gap-2">
              <label for="pr-amount">{{ ls.t().payment_requests_amount_fixed_label }}</label>
              <p-input-number inputId="pr-amount" [formControl]="amountControl" mode="currency" currency="EUR" locale="nl-NL"
                [min]="0" [max]="maxAmount" class="w-full"></p-input-number>
            </div>
          }
        </fieldset>
        <p class="mt-4 mb-3 font-medium" aria-live="polite">{{ ls.translate('payment_requests_selected', { count: selectedIds().size }) }}</p>
        @if (selectedIds().size > maxMembers) {
          <p class="m-0 mb-2 text-red-600 dark:text-red-400" role="alert">{{ ls.translate('charge_too_many', { max: maxMembers }) }}</p>
        }
        <p-button icon="pi pi-whatsapp" [label]="ls.translate('payment_requests_send', { count: selectedIds().size })"
          class="w-full" styleClass="w-full" [loading]="sending()" [disabled]="!canSend()" (onClick)="confirmSend()"></p-button>

        @if (notSent().length > 0) {
          <div class="mt-4 rounded-xl p-3 bg-orange-50 dark:bg-orange-950 text-orange-900 dark:text-orange-100" role="status">
            <p class="m-0 mb-2 font-semibold">{{ ls.t().payment_requests_not_sent_title }}</p>
            <ul class="m-0 pl-5">
              @for (r of notSent(); track r.userId) {
                <li>{{ r.fullName }}: {{ r.error }}</li>
              }
            </ul>
          </div>
        }
      </p-card>
    </div>

    <p-dialog [header]="ls.translate('payment_requests_phone_title', { name: phoneMember()?.fullName ?? '' })"
      [visible]="phoneMember() !== null" (visibleChange)="!$event && phoneMember.set(null)" [modal]="true"
      [style]="{ width: '420px' }" [breakpoints]="{ '768px': '90vw' }">
      <form class="flex flex-col gap-2" (ngSubmit)="savePhone()">
        <label for="pr-phone">{{ ls.t().phone_number }}</label>
        <input pInputText id="pr-phone" type="tel" autocomplete="off" [formControl]="phoneControl" class="w-full"
          aria-describedby="pr-phone-hint" [attr.aria-invalid]="phoneControl.invalid && phoneControl.dirty" />
        @if (phoneControl.invalid && phoneControl.dirty) {
          <small class="text-red-600 dark:text-red-400" role="alert">{{ ls.t().phone_number_invalid }}</small>
        }
        <small id="pr-phone-hint" class="text-surface-600 dark:text-surface-300">{{ ls.t().phone_number_hint }}</small>
      </form>
      <ng-template #footer>
        <p-button [label]="ls.t().cancel" icon="pi pi-times" [text]="true" severity="secondary" (onClick)="phoneMember.set(null)"></p-button>
        <p-button [label]="ls.t().save" icon="pi pi-check" [loading]="savingPhone()" [disabled]="phoneControl.invalid"
          (onClick)="savePhone()"></p-button>
      </ng-template>
    </p-dialog>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class PaymentRequestsComponent implements OnInit {
  private readonly service = inject(PaymentRequestService);
  private readonly messageService = inject(MessageService);
  private readonly confirmationService = inject(ConfirmationService);
  readonly ls = inject(LanguageService);

  readonly maxAmount = MAX_REQUEST_AMOUNT;
  readonly maxMembers = MAX_REQUEST_MEMBERS;
  readonly emptySet: ReadonlySet<string> = new Set();

  readonly members = signal<PaymentRequestMember[]>([]);
  readonly configured = signal(true);
  readonly loading = signal(true);
  readonly sending = signal(false);
  readonly savingPhone = signal(false);
  readonly filter = signal<PaymentRequestFilter>('negative');
  readonly selectedIds = signal<ReadonlySet<string>>(new Set());
  readonly results = signal<PaymentRequestResultItem[]>([]);
  readonly phoneMember = signal<PaymentRequestMember | null>(null);

  readonly searchControl = new FormControl('', { nonNullable: true });
  readonly amountModeControl = new FormControl<AmountMode>('owed', { nonNullable: true });
  readonly amountControl = new FormControl<number | null>(null, [
    Validators.required,
    Validators.min(0.01),
    Validators.max(MAX_REQUEST_AMOUNT),
  ]);
  readonly phoneControl = new FormControl('', { nonNullable: true, validators: [phoneNumberValidator] });

  private readonly search = toSignal(this.searchControl.valueChanges, { initialValue: '' });
  readonly amountMode = toSignal(this.amountModeControl.valueChanges, { initialValue: 'owed' as AmountMode });
  private readonly amountStatus = toSignal(this.amountControl.statusChanges, { initialValue: this.amountControl.status });

  readonly filterOptions = computed<FilterChipOption<PaymentRequestFilter>[]>(() => {
    const t = this.ls.t();
    return [
      { value: 'negative', label: t.payment_requests_filter_negative },
      { value: 'noPhone', label: t.payment_requests_filter_no_phone },
      { value: 'all', label: t.payment_requests_filter_all },
    ];
  });

  readonly visibleMembers = computed(() => {
    const query = this.search().trim().toLowerCase();
    const filter = this.filter();
    return this.members().filter(
      (m) => matchesFilter(m, filter) && (!query || m.fullName.toLowerCase().includes(query)),
    );
  });

  readonly selectableVisible = computed(() => this.visibleMembers().filter((m) => !!m.phoneNumber));

  readonly notSent = computed(() => this.results().filter((r) => !r.sent));

  readonly canSend = computed(
    () =>
      this.configured() &&
      !this.sending() &&
      this.selectedIds().size > 0 &&
      this.selectedIds().size <= MAX_REQUEST_MEMBERS &&
      (this.amountMode() === 'owed' || this.amountStatus() === 'VALID'),
  );

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.service
      .getOverview()
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: (overview) => {
          this.configured.set(overview.configured);
          this.members.set(overview.members);
          // Members who lost their number (or left) drop out of the selection
          const reachable = new Set(overview.members.filter((m) => m.phoneNumber).map((m) => m.userId));
          this.selectedIds.set(new Set([...this.selectedIds()].filter((id) => reachable.has(id))));
        },
        error: () =>
          this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().load_failed }),
      });
  }

  toggle(id: string): void {
    const next = new Set(this.selectedIds());
    if (next.has(id)) next.delete(id);
    else next.add(id);
    this.selectedIds.set(next);
  }

  selectVisible(): void {
    const next = new Set(this.selectedIds());
    for (const member of this.selectableVisible()) next.add(member.userId);
    this.selectedIds.set(next);
  }

  formatPhone(value: string): string {
    return formatPhoneNumber(value);
  }

  openPhoneDialog(member: PaymentRequestMember): void {
    this.phoneControl.reset(member.phoneNumber ? formatPhoneNumber(member.phoneNumber) : '');
    this.phoneMember.set(member);
  }

  savePhone(): void {
    const member = this.phoneMember();
    if (!member || this.phoneControl.invalid || this.savingPhone()) return;
    const value = normalizePhoneNumber(this.phoneControl.value) ?? '';
    this.savingPhone.set(true);
    this.service
      .setPhoneNumber(member.userId, value)
      .pipe(finalize(() => this.savingPhone.set(false)))
      .subscribe({
        next: (user) => {
          const phoneNumber = user?.phoneNumber ?? (value || null);
          this.members.update((list) => list.map((m) => (m.userId === member.userId ? { ...m, phoneNumber } : m)));
          if (!phoneNumber) {
            const next = new Set(this.selectedIds());
            next.delete(member.userId);
            this.selectedIds.set(next);
          }
          this.phoneMember.set(null);
          this.messageService.add({ severity: 'success', summary: this.ls.t().success, detail: this.ls.t().payment_requests_phone_saved });
        },
        error: (err: HttpErrorResponse) =>
          this.messageService.add({
            severity: 'error',
            summary: this.ls.t().error,
            detail: err.status === 400 ? this.ls.t().phone_number_invalid : this.ls.t().update_failed,
          }),
      });
  }

  confirmSend(): void {
    if (!this.canSend()) return;
    const count = this.selectedIds().size;
    const fixed = this.amountMode() === 'fixed' ? this.amountControl.value : null;
    this.confirmationService.confirm({
      header: this.ls.t().payment_requests_confirm_title,
      message:
        fixed === null
          ? this.ls.translate('payment_requests_confirm_owed', { count })
          : this.ls.translate('payment_requests_confirm_fixed', { count, amount: this.formatMoney(fixed) }),
      icon: 'pi pi-whatsapp',
      accept: () => this.send(fixed),
    });
  }

  private send(amount: number | null): void {
    this.sending.set(true);
    this.results.set([]);
    this.service
      .send({ userIds: [...this.selectedIds()], amount })
      .pipe(finalize(() => this.sending.set(false)))
      .subscribe({
        next: (result) => {
          this.results.set(result.results);
          this.messageService.add({
            severity: result.failedCount === 0 ? 'success' : 'warn',
            summary: this.ls.t().payment_requests,
            detail:
              result.failedCount === 0
                ? this.ls.translate('payment_requests_done', { sent: result.sentCount })
                : this.ls.translate('payment_requests_done_with_failures', { sent: result.sentCount, failed: result.failedCount }),
          });
          // Keep only the members it didn't reach selected, to fix and try again
          this.selectedIds.set(new Set(result.results.filter((r) => !r.sent).map((r) => r.userId)));
          this.load();
        },
        error: (err: HttpErrorResponse) => {
          const detail = err.status === 409 && typeof err.error?.detail === 'string' ? err.error.detail : this.ls.t().payment_requests_failed;
          this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail });
        },
      });
  }

  formatMoney(value: number): string {
    return new Intl.NumberFormat('nl-NL', { style: 'currency', currency: 'EUR' }).format(value);
  }
}
