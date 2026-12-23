import { ChangeDetectionStrategy, Component, inject, input, output } from '@angular/core';
import { ButtonModule } from '@openng/optimus-ui/button';
import { LanguageService } from '../../../core/services/language.service';

/**
 * Shown in place of a list whose first load failed, so a member doesn't mistake a network error for an empty list.
 * The app's counterpart is `Controls/ErrorStateView`; the texts are the same.
 */
@Component({
  selector: 'app-load-error',
  imports: [ButtonModule],
  template: `
    <div
      role="alert"
      class="flex flex-col items-center justify-center gap-3 p-10 text-center rounded-xl border border-dashed border-surface-300 dark:border-surface-600 bg-surface-50 dark:bg-surface-800/50 w-full"
    >
      <i class="pi pi-wifi text-5xl text-surface-400" aria-hidden="true"></i>
      <p class="m-0 text-lg font-semibold text-surface-900 dark:text-surface-0">{{ ls.t().load_error_title }}</p>
      <p class="m-0 text-surface-500 dark:text-surface-400">{{ message() || ls.t().load_error_hint }}</p>
      <p-button icon="pi pi-refresh" [label]="ls.t().load_error_retry" [loading]="retrying()" (onClick)="retry.emit()" />
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LoadErrorComponent {
  protected readonly ls = inject(LanguageService);
  /** Replaces the default hint, e.g. with the API's message. */
  readonly message = input<string | null>(null);
  /** Spins the button while the retry runs. */
  readonly retrying = input(false);
  readonly retry = output<void>();
}
