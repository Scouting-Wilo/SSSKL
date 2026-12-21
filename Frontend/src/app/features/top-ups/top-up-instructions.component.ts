import { ChangeDetectionStrategy, Component, effect, inject, input, signal, untracked } from '@angular/core';
import { ButtonModule } from '@openng/optimus-ui/button';
import { MessageService } from '@openng/optimus-ui/api';
import * as QRCode from 'qrcode';
import { TopUpService } from './services/top-up.service';
import { TopUpInstructionsDto } from '../../core/models/saldo-history.model';
import { LanguageService } from '../../core/services/language.service';

/**
 * "Zo waardeer je op" on Mijn saldo: the IBAN, a payment link and free text that admins set in the global settings.
 * Folded by default; open when the saldo is negative or the page was opened from a low-saldo push (?opwaarderen=1).
 * Shows nothing when no admin filled it in.
 */
@Component({
  selector: 'app-top-up-instructions',
  imports: [ButtonModule],
  template: `
    @if (instructions(); as info) {
      <section class="rounded-2xl ring-1 ring-surface-200 dark:ring-surface-700 bg-surface-0 dark:bg-surface-900" aria-labelledby="topup-how">
        <h2 id="topup-how" class="m-0">
          <button type="button" class="toggle w-full flex items-center justify-between gap-3 px-4 py-3 text-left font-semibold text-surface-900 dark:text-surface-0"
            [attr.aria-expanded]="open()" aria-controls="topup-how-body" (click)="open.set(!open())">
            <span class="flex items-center gap-2"><i class="pi pi-info-circle" aria-hidden="true"></i>{{ ls.t().topup_how }}</span>
            <i class="pi" [class.pi-chevron-down]="!open()" [class.pi-chevron-up]="open()" aria-hidden="true"></i>
          </button>
        </h2>
        @if (open()) {
          <div id="topup-how-body" class="px-4 pb-4 flex flex-col md:flex-row gap-4">
            <div class="flex flex-col gap-3 flex-1 min-w-0">
              @if (info.text) {
                <p class="m-0 whitespace-pre-line text-surface-700 dark:text-surface-200">{{ info.text }}</p>
              }
              @if (info.iban) {
                <dl class="m-0 grid grid-cols-[auto_1fr] gap-x-3 gap-y-1 items-center">
                  <dt class="text-sm text-surface-600 dark:text-surface-300">{{ ls.t().topup_iban }}</dt>
                  <dd class="m-0 flex items-center gap-1">
                    <span class="font-mono font-semibold tabular-nums">{{ info.iban }}</span>
                    <p-button icon="pi pi-copy" [text]="true" [rounded]="true" size="small" [ariaLabel]="ls.t().topup_copy_iban" (onClick)="copyIban(info.iban)" />
                  </dd>
                  @if (info.accountName) {
                    <dt class="text-sm text-surface-600 dark:text-surface-300">{{ ls.t().topup_account_name }}</dt>
                    <dd class="m-0">{{ info.accountName }}</dd>
                  }
                </dl>
              }
              @if (info.paymentLink) {
                <div>
                  <a class="p-button p-component no-underline inline-flex items-center gap-2" [href]="info.paymentLink" target="_blank" rel="noopener noreferrer">
                    <i class="pi pi-external-link" aria-hidden="true"></i><span>{{ ls.t().topup_pay }}</span>
                  </a>
                </div>
              }
            </div>
            <!-- On a computer: scan the payment link with a phone. A phone taps the button instead. -->
            @if (qrDataUrl(); as qr) {
              <img class="qr hidden md:block self-start rounded-lg" [src]="qr" width="160" height="160" [alt]="ls.t().topup_qr_alt" />
            }
          </div>
        }
      </section>
    }
  `,
  styles: `
    .toggle { background: none; border: 0; cursor: pointer; border-radius: 1rem; font: inherit; }
    .toggle:focus-visible { outline: 2px solid var(--p-primary-500); outline-offset: -2px; }
    .qr { background: #fff; padding: .25rem; }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TopUpInstructionsComponent {
  private readonly topUps = inject(TopUpService);
  private readonly messageService = inject(MessageService);
  readonly ls = inject(LanguageService);

  /** Open it from the start (negative saldo, or opened from a low-saldo push). */
  readonly expanded = input(false);

  readonly instructions = signal<TopUpInstructionsDto | null>(null);
  readonly open = signal(false);
  readonly qrDataUrl = signal<string | null>(null);

  constructor() {
    effect(() => {
      if (this.expanded()) untracked(() => this.open.set(true));
    });
    this.topUps.getInstructions().subscribe({
      next: (info) => {
        if (!info.configured) return;
        this.instructions.set(info);
        if (info.showQr && info.paymentLink) {
          QRCode.toDataURL(info.paymentLink, { width: 320, margin: 1, color: { dark: '#000000', light: '#ffffff' } })
            .then(url => this.qrDataUrl.set(url))
            .catch(err => console.error('Failed to draw the payment QR code', err));
        }
      },
      // Optional: without instructions the page works as before.
      error: (err) => console.error('Failed to load the top-up instructions', err),
    });
  }

  copyIban(iban: string): void {
    navigator.clipboard?.writeText(iban.replaceAll(' ', ''))
      .then(() => this.messageService.add({ severity: 'success', summary: this.ls.t().topup_iban_copied }))
      .catch(err => console.error('Copying the IBAN failed', err));
  }
}
