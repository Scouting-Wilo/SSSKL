import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { MessageService } from '@openng/optimus-ui/api';
import { finalize } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { LanguageService } from '../../core/services/language.service';

/**
 * Shown to self-registered accounts until an admin approves them (`membershipPending` from GET /me); the API
 * refuses them everything but their own account.
 */
@Component({
  selector: 'app-pending',
  imports: [CardModule, ButtonModule, RouterLink],
  template: `
    <div class="flex justify-center sm:mt-10">
      <p-card class="max-w-xl w-full">
        <div class="flex flex-col items-center gap-4 text-center">
          <i class="pi pi-hourglass text-5xl text-primary" aria-hidden="true"></i>
          <h1 class="text-2xl font-bold m-0 text-surface-900 dark:text-surface-0">
            {{ ls.t().membership_pending_title }}
          </h1>
          <p class="m-0">{{ ls.t().membership_pending_message }}</p>
          <p class="m-0 text-sm text-muted-color">{{ ls.t().membership_pending_hint }}</p>
          <div class="flex flex-wrap justify-center gap-2 mt-2">
            <p-button
              icon="pi pi-refresh"
              [label]="ls.t().membership_pending_check"
              [loading]="checking()"
              (onClick)="check()"
            />
            <p-button
              icon="pi pi-cog"
              [label]="ls.t().settings"
              severity="secondary"
              [outlined]="true"
              routerLink="/settings"
            />
            @if (!auth.isEmbedded) {
              <p-button
                icon="pi pi-sign-out"
                [label]="ls.t().logout"
                severity="secondary"
                [text]="true"
                (onClick)="auth.logout()"
              />
            }
          </div>
        </div>
      </p-card>
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(window:focus)': 'checkQuietly()',
    '(document:visibilitychange)': 'checkQuietly()',
  },
})
export default class PendingComponent {
  /** Coming back to the page checks again by itself, at most this often. */
  static readonly QUIET_CHECK_INTERVAL_MS = 15_000;
  private lastQuietCheck = 0;

  protected readonly auth = inject(AuthService);
  protected readonly ls = inject(LanguageService);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);

  protected readonly checking = signal(false);

  check(): void {
    this.checking.set(true);
    this.auth
      .reloadCurrentUser()
      .pipe(finalize(() => this.checking.set(false)))
      .subscribe({
        next: (user) => {
          if (user.membershipPending) {
            this.messages.add({ severity: 'info', summary: this.ls.t().membership_pending_title, detail: this.ls.t().membership_pending_still });
          } else {
            this.continueAsMember();
          }
        },
        error: () =>
          this.messages.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().load_failed }),
      });
  }

  /**
   * Coming back to the tab or the app (an admin may have approved the account meanwhile, which also sends a push and an
   * email): checks without a message, and continues as a member once approved.
   */
  checkQuietly(): void {
    if (document.visibilityState === 'hidden' || this.checking()) return;
    const now = Date.now();
    if (now - this.lastQuietCheck < PendingComponent.QUIET_CHECK_INTERVAL_MS) return;
    this.lastQuietCheck = now;
    this.auth.reloadCurrentUser().subscribe({
      next: (user) => {
        if (!user.membershipPending) this.continueAsMember();
      },
      error: () => undefined,
    });
  }

  /**
   * The access token still carries the old roles, and role-bound endpoints (ordering) check those: get a fresh
   * one first. In the app the native session owns the tokens, so it only navigates.
   */
  private continueAsMember(): void {
    if (this.auth.isEmbedded) {
      void this.router.navigate(['/pos']);
      return;
    }
    this.auth.refreshTokens().subscribe({
      next: () => void this.router.navigate(['/pos']),
      error: () => void this.router.navigate(['/pos']),
    });
  }
}
