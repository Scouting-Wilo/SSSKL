import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ButtonModule } from '@openng/optimus-ui/button';
import { AuthService } from '../../core/auth/auth.service';
import { EmbeddedService } from '../../core/services/embedded.service';
import { LanguageService } from '../../core/services/language.service';
import { YearInReviewService, hasYearInReview } from './services/year-in-review.service';

/** localStorage key (per user) holding the Jaaroverzicht year whose banner was closed. */
export const YEAR_IN_REVIEW_DISMISSED_KEY = 'ssskl.yearInReviewDismissed.';

/**
 * A banner on the POS while the Jaaroverzicht is live: members only (not kiosk accounts, admins' previews or the
 * mobile app, which has a Meer entry), hidden for that year once closed.
 */
@Component({
  selector: 'app-year-in-review-banner',
  imports: [RouterLink, ButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (year(); as y) {
      <section class="yir-banner mb-4 p-4 rounded-2xl text-white flex items-center gap-4" aria-labelledby="yir-banner-title">
        <i class="pi pi-gift text-3xl shrink-0" aria-hidden="true"></i>
        <div class="flex flex-col min-w-0 flex-1">
          <h2 id="yir-banner-title" class="text-lg font-bold m-0">{{ ls.translate('yir_banner_title', { year: y }) }}</h2>
          <p class="m-0 text-sm">{{ ls.t().yir_banner_text }}</p>
        </div>
        <a routerLink="/jaaroverzicht" class="open-link shrink-0 px-4 py-2 rounded-full bg-white font-semibold no-underline">{{ ls.t().yir_banner_open }}</a>
        <p-button icon="pi pi-times" [text]="true" [rounded]="true" size="small" styleClass="dismiss-button text-white"
                  [ariaLabel]="ls.t().yir_banner_dismiss" (onClick)="dismiss(y)" />
      </section>
    }
  `,
  styles: [`
    .yir-banner { background: linear-gradient(120deg, #022c22, #065f46 55%, #047857); }
    .open-link { color: #065f46; }
    :host ::ng-deep .dismiss-button { color: #fff; }
  `],
})
export class YearInReviewBannerComponent {
  private readonly service = inject(YearInReviewService);
  private readonly auth = inject(AuthService);
  private readonly embedded = inject(EmbeddedService);
  readonly ls = inject(LanguageService);

  readonly dismissedYear = signal<number | null>(null);

  private readonly isMember = computed(() => {
    const roles = this.auth.currentUser()?.roles ?? [];
    return hasYearInReview(roles) && !roles.includes('Kiosk') && !this.embedded.isEmbedded;
  });

  readonly year = computed(() => {
    const status = this.service.status();
    if (!this.isMember() || !status?.available || status.isPreview || !status.year) return null;
    return this.dismissedYear() === status.year ? null : status.year;
  });

  constructor() {
    effect(() => {
      const userId = this.auth.currentUser()?.id;
      if (!userId || !this.isMember()) return;
      untracked(() => {
        this.dismissedYear.set(this.readDismissed(userId));
        // The sidebar loads the status too; ask again only when nothing is known yet.
        if (!this.service.status()) this.service.refreshStatus();
      });
    });
  }

  dismiss(year: number): void {
    this.dismissedYear.set(year);
    const userId = this.auth.currentUser()?.id;
    if (!userId) return;
    try {
      localStorage.setItem(YEAR_IN_REVIEW_DISMISSED_KEY + userId, String(year));
    } catch {
      // Private mode: hidden for this visit only.
    }
  }

  private readDismissed(userId: string): number | null {
    try {
      const value = Number(localStorage.getItem(YEAR_IN_REVIEW_DISMISSED_KEY + userId));
      return Number.isFinite(value) && value > 0 ? value : null;
    } catch {
      return null;
    }
  }
}
