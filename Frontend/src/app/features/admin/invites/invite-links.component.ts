import { ChangeDetectionStrategy, Component, DOCUMENT, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { DialogModule } from '@openng/optimus-ui/dialog';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { InputNumberModule } from '@openng/optimus-ui/inputnumber';
import { SelectModule } from '@openng/optimus-ui/select';
import { TagModule } from '@openng/optimus-ui/tag';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import * as QRCode from 'qrcode';
import { InviteLinkDto, InviteLinkService, inviteUrl } from '../../../core/services/invite-link.service';
import { LanguageService } from '../../../core/services/language.service';
import { FriendlyDatePipe } from '../../../shared/pipes/friendly-date.pipe';
import { ConfirmDialogModule } from '@openng/optimus-ui/confirmdialog';

/** Admin page: make, show (as a QR code) and revoke invite links that skip approval. */
@Component({
  selector: 'app-invite-links',
  imports: [ReactiveFormsModule, ButtonModule, CardModule, DialogModule, InputTextModule, InputNumberModule, SelectModule, TagModule, FriendlyDatePipe, ConfirmDialogModule],
  template: `
    <p-confirm-dialog />
    <div class="max-w-4xl">
      <h1 class="text-2xl font-bold mt-0 mb-1 text-surface-900 dark:text-surface-0">{{ ls.t().invites_title }}</h1>
      <p class="mt-0 mb-5 text-surface-600 dark:text-surface-300">{{ ls.t().invites_intro }}</p>

      <p-card styleClass="mb-5">
        <form [formGroup]="form" (ngSubmit)="create()" class="grid grid-cols-1 sm:grid-cols-3 gap-4 items-end">
          <div class="flex flex-col gap-2">
            <label for="invite-days" class="font-medium">{{ ls.t().invites_valid_for }}</label>
            <p-select inputId="invite-days" formControlName="validDays" [options]="dayOptions()" optionLabel="label" optionValue="value" />
          </div>
          <div class="flex flex-col gap-2">
            <label for="invite-max" class="font-medium">{{ ls.t().invites_max_uses }}</label>
            <p-inputNumber inputId="invite-max" formControlName="maxUses" [min]="1" [max]="500" [placeholder]="ls.t().invites_unlimited" />
          </div>
          <div class="flex flex-col gap-2">
            <label for="invite-note" class="font-medium">{{ ls.t().invites_note }}</label>
            <input pInputText id="invite-note" formControlName="note" maxlength="100" [placeholder]="ls.t().invites_note_placeholder" />
          </div>
          <div class="sm:col-span-3">
            <p-button type="submit" icon="pi pi-link" [label]="ls.t().invites_create" [loading]="creating()" [disabled]="form.invalid" />
          </div>
        </form>
      </p-card>

      @if (loadFailed()) {
        <div role="alert" class="flex flex-wrap items-center gap-3 p-4 rounded-xl bg-surface-100 dark:bg-surface-800">
          <span>{{ ls.t().load_failed }}</span>
          <p-button icon="pi pi-refresh" [label]="ls.t().refresh" size="small" [outlined]="true" (onClick)="load()" />
        </div>
      } @else {
        <h2 class="text-lg font-semibold mb-3">{{ ls.t().invites_active }}</h2>
        @for (link of active(); track link.id) {
          <div class="invite-row">
            <div class="min-w-0 flex-1">
              <div class="font-semibold truncate">{{ link.note || ls.t().invites_no_note }}</div>
              <div class="text-sm text-surface-600 dark:text-surface-300">
                {{ ls.translate('invites_expires', { when: (link.expiresOn | friendlyDate) }) }} ·
                {{ link.maxUses ? ls.translate('invites_used_of', { used: link.useCount, max: link.maxUses }) : ls.translate('invites_used', { used: link.useCount }) }}
              </div>
            </div>
            <div class="flex gap-1 shrink-0">
              <p-button icon="pi pi-qrcode" [label]="ls.t().invites_show" size="small" (onClick)="show(link)" />
              <p-button icon="pi pi-copy" [text]="true" [rounded]="true" size="small" [ariaLabel]="ls.t().invites_copy" (onClick)="copy(link)" />
              <p-button icon="pi pi-ban" [text]="true" [rounded]="true" severity="danger" size="small" [ariaLabel]="ls.t().invites_revoke" (onClick)="confirmRevoke(link)" />
            </div>
          </div>
        } @empty {
          @if (!loading()) {
            <p class="text-surface-600 dark:text-surface-300">{{ ls.t().invites_none_active }}</p>
          }
        }

        @if (inactive().length > 0) {
          <h2 class="text-lg font-semibold mt-6 mb-3">{{ ls.t().invites_past }}</h2>
          @for (link of inactive(); track link.id) {
            <div class="invite-row opacity-75">
              <div class="min-w-0 flex-1">
                <div class="font-semibold truncate">{{ link.note || ls.t().invites_no_note }}</div>
                <div class="text-sm text-surface-600 dark:text-surface-300">
                  {{ ls.translate('invites_used', { used: link.useCount }) }} · {{ ls.translate('invites_made_by', { name: link.createdByName }) }}
                </div>
              </div>
              <p-tag [value]="link.revokedOn ? ls.t().invites_revoked : ls.t().invites_expired" severity="secondary" />
            </div>
          }
        }
      }
    </div>

    <p-dialog [header]="shown()?.note || ls.t().invites_title" [modal]="true" [visible]="!!shown()" (visibleChange)="!$event && shown.set(null)"
      [maximizable]="true" [style]="{ width: '30rem' }" [breakpoints]="{ '640px': '95vw' }" [draggable]="false" [dismissableMask]="true">
      @if (shown(); as link) {
        <div class="flex flex-col items-center gap-3 text-center">
          <p class="m-0 text-lg font-semibold">{{ ls.t().invites_scan }}</p>
          @if (qrDataUrl(); as qr) {
            <img [src]="qr" [alt]="ls.t().invites_qr_alt" class="qr" width="320" height="320" />
          }
          <code class="break-all text-sm">{{ urlOf(link) }}</code>
          <p class="m-0 text-sm text-surface-600 dark:text-surface-300">{{ ls.translate('invites_expires', { when: (link.expiresOn | friendlyDate) }) }}</p>
          <p-button icon="pi pi-copy" [label]="ls.t().invites_copy" [outlined]="true" (onClick)="copy(link)" />
        </div>
      }
    </p-dialog>
  `,
  styles: [`
    .invite-row { display: flex; align-items: center; gap: .75rem; padding: .75rem 0; border-bottom: 1px solid var(--p-content-border-color); }
    .qr { width: min(100%, 70vh); height: auto; image-rendering: pixelated; background: #fff; border-radius: .5rem; }
  `],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class InviteLinksComponent implements OnInit {
  readonly ls = inject(LanguageService);
  private readonly service = inject(InviteLinkService);
  private readonly messages = inject(MessageService);
  private readonly confirmation = inject(ConfirmationService);
  private readonly document = inject(DOCUMENT);
  private readonly fb = inject(FormBuilder);

  readonly links = signal<InviteLinkDto[]>([]);
  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly creating = signal(false);
  readonly shown = signal<InviteLinkDto | null>(null);
  readonly qrDataUrl = signal<string | null>(null);

  readonly active = computed(() => this.links().filter(l => l.isActive));
  readonly inactive = computed(() => this.links().filter(l => !l.isActive));

  readonly dayOptions = computed(() => [1, 3, 7, 14, 30].map(value => ({
    value,
    label: value === 1 ? this.ls.t().invites_one_day : this.ls.translate('invites_days', { count: value }),
  })));

  readonly form = this.fb.group({
    validDays: this.fb.nonNullable.control(7, Validators.required),
    maxUses: this.fb.control<number | null>(null, [Validators.min(1), Validators.max(500)]),
    note: this.fb.control<string | null>(null, Validators.maxLength(100)),
  });

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.loadFailed.set(false);
    this.service.getAll().subscribe({
      next: links => {
        this.links.set(links);
        this.loading.set(false);
      },
      error: err => {
        console.error(err);
        this.loading.set(false);
        this.loadFailed.set(true);
      },
    });
  }

  create(): void {
    if (this.form.invalid || this.creating()) {
      return;
    }
    const value = this.form.getRawValue();
    this.creating.set(true);
    this.service.create({ validDays: value.validDays, maxUses: value.maxUses ?? null, note: value.note?.trim() || null }).subscribe({
      next: link => {
        this.creating.set(false);
        this.links.update(links => [link, ...links]);
        this.form.reset({ validDays: 7, maxUses: null, note: null });
        this.show(link);
      },
      error: err => {
        console.error(err);
        this.creating.set(false);
        this.messages.add({ severity: 'error', summary: this.ls.t().error, detail: err?.error?.detail ?? this.ls.t().invites_create_failed });
      },
    });
  }

  urlOf(link: InviteLinkDto): string {
    return inviteUrl(this.document.location?.origin ?? '', link.code);
  }

  show(link: InviteLinkDto): void {
    this.qrDataUrl.set(null);
    this.shown.set(link);
    QRCode.toDataURL(this.urlOf(link), { width: 640, margin: 2, color: { dark: '#000000', light: '#ffffff' } })
      .then(url => this.qrDataUrl.set(url))
      .catch(err => console.error('Failed to draw the invite QR code', err));
  }

  async copy(link: InviteLinkDto): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.urlOf(link));
      this.messages.add({ severity: 'success', summary: this.ls.t().invites_copied });
    } catch {
      this.messages.add({ severity: 'warn', summary: this.ls.t().invites_copy_failed, detail: this.urlOf(link) });
    }
  }

  confirmRevoke(link: InviteLinkDto): void {
    this.confirmation.confirm({
      header: this.ls.t().invites_revoke,
      message: this.ls.t().invites_revoke_confirm,
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: this.ls.t().invites_revoke,
      rejectLabel: this.ls.t().cancel,
      acceptButtonStyleClass: 'p-button-danger',
      accept: () => this.service.revoke(link.id).subscribe({
        next: () => this.links.update(links => links.map(l => l.id === link.id ? { ...l, isActive: false, revokedOn: new Date().toISOString() } : l)),
        error: err => {
          console.error(err);
          this.messages.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().invites_revoke_failed });
        },
      }),
    });
  }
}
