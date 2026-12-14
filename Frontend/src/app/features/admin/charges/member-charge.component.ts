import { Component, ChangeDetectionStrategy, inject, signal, computed, OnInit } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { InputNumberModule } from '@openng/optimus-ui/inputnumber';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { SelectModule } from '@openng/optimus-ui/select';
import { MessageService } from '@openng/optimus-ui/api';
import { TopUpService } from '../../top-ups/services/top-up.service';
import { ApplicationUserService } from '../../users/services/application-user.service';
import { ApplicationUserDto } from '../../../core/models/application-user.model';
import { MemberChargeDto, MemberChargePreviewDto } from '../../../core/models/top-up.model';
import { LanguageService } from '../../../core/services/language.service';

/** Limits the API enforces too (MemberChargeDtoValidator). */
export const MAX_CHARGE_AMOUNT = 1000;
export const MAX_CHARGE_MEMBERS = 500;
export const MAX_CHARGE_DESCRIPTION = 100;

/** Roles that don't make an account a paying member; the API refuses to charge accounts with only these. */
const NON_MEMBER_ROLES = ['Kiosk', 'Guest', 'Reviewer'];

/** Members the API lets you charge: active, approved and with a role other than kiosk, guest or reviewer. */
export function isChargeable(user: ApplicationUserDto): boolean {
  return !user.archivedOn && !user.membershipPending && (user.roles ?? []).some(r => !NON_MEMBER_ROLES.includes(r));
}

/**
 * Charges an amount to many members at once (e.g. "Contributie 2027"): pick members, enter amount and description,
 * check the preview (who goes below the minimum saldo), then book it. Each member gets a negative top-up with the
 * description in their saldo history and a notification.
 */
@Component({
  selector: 'app-member-charge',
  imports: [ReactiveFormsModule, CurrencyPipe, RouterLink, ButtonModule, CardModule, InputNumberModule, InputTextModule, SelectModule],
  template: `
    <div class="flex flex-wrap justify-between items-center gap-2 mb-4">
      <h1 class="text-2xl font-bold m-0 text-surface-900 dark:text-surface-0">{{ ls.t().charge_members }}</h1>
      <p-button icon="pi pi-arrow-left" [label]="ls.t().top_ups" [text]="true" routerLink="/admin/topups"></p-button>
    </div>
    <p class="mt-0 mb-4 text-surface-600 dark:text-surface-300">{{ ls.t().charge_members_hint }}</p>

    <div class="grid grid-cols-1 lg:grid-cols-2 gap-4">
      <p-card>
        <form [formGroup]="form" class="flex flex-col gap-4" (ngSubmit)="loadPreview()">
          <div class="flex flex-col gap-2">
            <label for="charge-amount">{{ ls.t().charge_amount }}</label>
            <p-input-number inputId="charge-amount" formControlName="amount" mode="currency" currency="EUR" locale="nl-NL"
              [min]="0" [max]="maxAmount" class="w-full"></p-input-number>
          </div>
          <div class="flex flex-col gap-2">
            <label for="charge-description">{{ ls.t().charge_description }}</label>
            <input pInputText id="charge-description" formControlName="description" [maxlength]="maxDescription"
              [placeholder]="ls.t().charge_description_placeholder" class="w-full" />
          </div>
          <p class="m-0 font-medium" aria-live="polite">
            {{ ls.translate('charge_selected_count', { count: selectedIds().size }) }}
            @if (formTotal() > 0) {
              <span class="text-surface-600 dark:text-surface-300">({{ formTotal() | currency:'EUR' }})</span>
            }
          </p>
          @if (selectedIds().size > maxMembers) {
            <p class="m-0 text-red-600 dark:text-red-400" role="alert">{{ ls.translate('charge_too_many', { max: maxMembers }) }}</p>
          }
          <p-button type="submit" icon="pi pi-eye" [label]="ls.t().charge_preview" [loading]="loadingPreview()"
            [disabled]="!canPreview()"></p-button>
        </form>
      </p-card>

      <p-card>
        <h2 class="text-lg font-bold m-0 mb-3">{{ ls.t().charge_pick_members }}</h2>
        <div class="flex flex-wrap items-end gap-2 mb-3">
          <div class="flex flex-col gap-2 flex-1 min-w-48">
            <label for="charge-role">{{ ls.t().charge_select_role }}</label>
            <p-select inputId="charge-role" [formControl]="roleControl" [options]="roleOptions()" [placeholder]="ls.t().charge_choose_role"
              class="w-full" appendTo="body"></p-select>
          </div>
          <p-button icon="pi pi-check-square" [label]="ls.t().charge_select_role_button" [outlined]="true"
            [disabled]="!roleControl.value" (onClick)="selectRole()"></p-button>
          <p-button icon="pi pi-times" [label]="ls.t().charge_clear_selection" [text]="true" severity="secondary"
            [disabled]="selectedIds().size === 0" (onClick)="clearSelection()"></p-button>
        </div>
        <label for="charge-search" class="sr-only">{{ ls.t().search_people }}</label>
        <input pInputText id="charge-search" type="search" [formControl]="searchControl" [placeholder]="ls.t().search_people" class="w-full mb-3" />
        @if (loadingMembers()) {
          <p class="m-0 text-surface-500">{{ ls.t().loading }}</p>
        } @else {
          <ul class="list-none m-0 p-0 max-h-96 overflow-y-auto flex flex-col gap-1" [attr.aria-label]="ls.t().charge_pick_members">
            @for (member of visibleMembers(); track member.id) {
              <li>
                <label class="flex items-center gap-3 rounded-lg px-2 py-2 min-h-11 cursor-pointer hover:bg-surface-100 dark:hover:bg-surface-800">
                  <input type="checkbox" class="w-5 h-5" [checked]="selectedIds().has(member.id)" (change)="toggle(member.id)" />
                  <span class="flex-1 min-w-0 truncate">{{ member.fullName || member.userName }}</span>
                  <span class="tabular-nums text-sm text-surface-600 dark:text-surface-300">{{ member.saldo | currency:'EUR' }}</span>
                </label>
              </li>
            } @empty {
              <li class="py-4 text-center text-surface-500">{{ ls.t().no_people_found }}</li>
            }
          </ul>
        }
      </p-card>
    </div>

    @if (preview(); as p) {
      <p-card class="block mt-4">
        <h2 class="text-lg font-bold m-0 mb-2">{{ ls.t().charge_check_title }}</h2>
        <p class="mt-0 mb-3">
          {{ ls.translate('charge_summary', { count: p.members.length, amount: formatMoney(form.controls.amount.value ?? 0), total: formatMoney(p.total) }) }}
        </p>
        @if (p.belowMinimumCount > 0) {
          <div class="rounded-xl p-3 mb-3 bg-orange-50 dark:bg-orange-950 text-orange-900 dark:text-orange-100" role="alert">
            <p class="m-0 mb-2 font-semibold">
              {{ ls.translate('charge_below_minimum', { count: p.belowMinimumCount, minimum: formatMoney(p.minimumSaldo ?? 0) }) }}
            </p>
            <ul class="m-0 pl-5">
              @for (m of belowMinimum(); track m.userId) {
                <li>{{ m.fullName }}: {{ m.saldo | currency:'EUR' }} → <strong>{{ m.newSaldo | currency:'EUR' }}</strong></li>
              }
            </ul>
            <label class="flex items-center gap-2 mt-3 font-medium cursor-pointer">
              <input type="checkbox" class="w-5 h-5" id="charge-allow-below" [formControl]="allowBelowControl" />
              {{ ls.t().charge_book_anyway }}
            </label>
          </div>
        }
        <div class="flex flex-wrap gap-2 justify-end">
          <p-button [label]="ls.t().cancel" icon="pi pi-times" [text]="true" severity="secondary" (onClick)="preview.set(null)"></p-button>
          <p-button [label]="ls.translate('charge_confirm', { count: p.members.length })" icon="pi pi-check" severity="danger"
            [loading]="charging()" [disabled]="!canConfirm()" (onClick)="confirm()"></p-button>
        </div>
      </p-card>
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class MemberChargeComponent implements OnInit {
  private readonly topUpService = inject(TopUpService);
  private readonly userService = inject(ApplicationUserService);
  private readonly messageService = inject(MessageService);
  private readonly fb = inject(FormBuilder);
  readonly ls = inject(LanguageService);

  readonly maxAmount = MAX_CHARGE_AMOUNT;
  readonly maxMembers = MAX_CHARGE_MEMBERS;
  readonly maxDescription = MAX_CHARGE_DESCRIPTION;

  readonly form = this.fb.group({
    amount: this.fb.control<number | null>(null, [Validators.required, Validators.min(0.01), Validators.max(MAX_CHARGE_AMOUNT)]),
    description: this.fb.nonNullable.control('', [Validators.required, Validators.maxLength(MAX_CHARGE_DESCRIPTION)]),
  });
  readonly roleControl = new FormControl<string | null>(null);
  readonly searchControl = new FormControl('', { nonNullable: true });
  readonly allowBelowControl = new FormControl(false, { nonNullable: true });

  readonly members = signal<ApplicationUserDto[]>([]);
  readonly loadingMembers = signal(true);
  readonly selectedIds = signal<ReadonlySet<string>>(new Set());
  readonly loadingPreview = signal(false);
  readonly charging = signal(false);
  /** The checked preview; any change to the form or the selection throws it away. */
  readonly preview = signal<MemberChargePreviewDto | null>(null);
  private previewFor: string | null = null;

  private readonly formValue = toSignal(this.form.valueChanges, { initialValue: this.form.value });
  private readonly formStatus = toSignal(this.form.statusChanges, { initialValue: this.form.status });
  private readonly search = toSignal(this.searchControl.valueChanges, { initialValue: '' });
  private readonly allowBelow = toSignal(this.allowBelowControl.valueChanges, { initialValue: false });

  readonly roleOptions = computed(() =>
    [...new Set(this.members().flatMap(m => m.roles ?? []))].filter(r => !NON_MEMBER_ROLES.includes(r)).sort((a, b) => a.localeCompare(b)));

  readonly visibleMembers = computed(() => {
    const query = this.search().trim().toLowerCase();
    return query
      ? this.members().filter(m => (m.fullName ?? '').toLowerCase().includes(query) || (m.userName ?? '').toLowerCase().includes(query))
      : this.members();
  });

  readonly formTotal = computed(() => (this.formValue().amount ?? 0) * this.selectedIds().size);

  readonly canPreview = computed(() =>
    this.formStatus() === 'VALID' && !!this.formValue().description?.trim()
    && this.selectedIds().size > 0 && this.selectedIds().size <= MAX_CHARGE_MEMBERS && !this.loadingPreview());

  readonly belowMinimum = computed(() => this.preview()?.members.filter(m => m.belowMinimum) ?? []);

  readonly canConfirm = computed(() => {
    const p = this.preview();
    return !!p && !this.charging() && (p.belowMinimumCount === 0 || this.allowBelow());
  });

  constructor() {
    this.form.valueChanges.subscribe(() => this.invalidatePreview());
  }

  ngOnInit(): void {
    this.userService.getAdminUsers().pipe(finalize(() => this.loadingMembers.set(false))).subscribe({
      next: page => this.members.set(
        (page.items ?? []).filter(isChargeable).sort((a, b) => (a.fullName || a.userName).localeCompare(b.fullName || b.userName))),
      error: () => this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().load_failed })
    });
  }

  toggle(id: string): void {
    const next = new Set(this.selectedIds());
    if (next.has(id)) {
      next.delete(id);
    } else {
      next.add(id);
    }
    this.setSelection(next);
  }

  /** Adds everyone with the chosen role to the selection. */
  selectRole(): void {
    const role = this.roleControl.value;
    if (!role) return;
    const next = new Set(this.selectedIds());
    for (const member of this.members()) {
      if (member.roles?.includes(role)) next.add(member.id);
    }
    this.setSelection(next);
  }

  clearSelection(): void {
    this.setSelection(new Set());
  }

  loadPreview(): void {
    if (!this.canPreview()) return;
    const dto = this.dto(false);
    const fingerprint = JSON.stringify(dto);
    this.loadingPreview.set(true);
    this.topUpService.previewCharge(dto).pipe(finalize(() => this.loadingPreview.set(false))).subscribe({
      next: preview => {
        this.allowBelowControl.setValue(false);
        this.previewFor = fingerprint;
        this.preview.set(preview);
      },
      error: () => this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().charge_failed })
    });
  }

  confirm(): void {
    const preview = this.preview();
    if (!preview || !this.canConfirm()) return;
    const dto = this.dto(preview.belowMinimumCount > 0 && this.allowBelowControl.value);
    if (JSON.stringify({ ...dto, allowBelowMinimum: false }) !== this.previewFor) {
      this.invalidatePreview();
      return;
    }
    this.charging.set(true);
    this.topUpService.charge(dto).pipe(finalize(() => this.charging.set(false))).subscribe({
      next: result => {
        this.messageService.add({
          severity: 'success', summary: this.ls.t().success,
          detail: this.ls.translate('charge_done', { count: result.count, total: this.formatMoney(result.total) })
        });
        this.form.reset({ amount: null, description: '' });
        this.setSelection(new Set());
        this.ngOnInit();
      },
      error: (err: HttpErrorResponse) => {
        const detail = err.status === 409 && typeof err.error?.detail === 'string' ? err.error.detail : this.ls.t().charge_failed;
        this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail });
      }
    });
  }

  private dto(allowBelowMinimum: boolean): MemberChargeDto {
    return {
      userIds: [...this.selectedIds()].sort((a, b) => a.localeCompare(b)),
      amount: this.form.controls.amount.value ?? 0,
      description: this.form.controls.description.value.trim(),
      allowBelowMinimum
    };
  }

  private setSelection(ids: ReadonlySet<string>): void {
    this.selectedIds.set(ids);
    this.invalidatePreview();
  }

  private invalidatePreview(): void {
    this.preview.set(null);
    this.previewFor = null;
  }

  formatMoney(value: number): string {
    return new Intl.NumberFormat('nl-NL', { style: 'currency', currency: 'EUR' }).format(value);
  }
}
