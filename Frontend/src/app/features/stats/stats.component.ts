import { CommonModule, CurrencyPipe, DatePipe, DecimalPipe, formatCurrency } from '@angular/common';
import { ChangeDetectionStrategy, Component, LOCALE_ID, computed, effect, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterModule } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { map } from 'rxjs';
import { ProgressSpinnerModule } from '@openng/optimus-ui/progressspinner';
import { TagModule } from '@openng/optimus-ui/tag';
import { ButtonModule } from '@openng/optimus-ui/button';
import { MessageService } from '@openng/optimus-ui/api';
import { AuthService } from '../../core/auth/auth.service';
import { UserStat } from '../../core/models/user-stat.model';
import { AchievementEntry } from '../../core/models/achievement.model';
import { LanguageService } from '../../core/services/language.service';
import { AchievementService } from '../achievements/services/achievement.service';
import { ApplicationUserService } from '../users/services/application-user.service';
import { ResolveApiUrlPipe } from '../../shared/pipes/resolve-api-url.pipe';
import { FriendlyDatePipe } from '../../shared/pipes/friendly-date.pipe';
import { FilterChipOption, FilterChipsComponent } from '../../shared/components/filter-chips/filter-chips.component';
import { YearInReviewDto } from '../../core/models/year-in-review.model';
import { YearInReviewService, hasYearInReview } from '../year-in-review/services/year-in-review.service';

export type StatsScope = 'all' | 'year';

@Component({
  selector: 'app-stats',
  imports: [CommonModule, CurrencyPipe, DatePipe, DecimalPipe, ProgressSpinnerModule, RouterModule, TagModule, ButtonModule, ResolveApiUrlPipe, FriendlyDatePipe, FilterChipsComponent],
  template: `
    <div class="max-w-6xl mx-auto flex flex-col gap-6">
      <header class="flex flex-col gap-1">
        <span class="text-sm font-semibold uppercase tracking-wider text-primary">{{ viewingOwnStats() ? ls.t().stats_own_kicker : ls.t().stats_other_kicker }}</span>
        <h1 class="text-3xl font-bold m-0 text-surface-900 dark:text-surface-0">
          {{ viewingOwnStats() ? ls.t().stats_own_title : ls.translate('stats_other_title', { name: displayedUserName() ?? ls.t().stats_user }) }}
        </h1>
        <p class="text-surface-500 m-0">{{ viewingOwnStats() ? ls.t().stats_own_intro : ls.t().stats_other_intro }}</p>
        <!-- Recalculating rebuilds the numbers from scratch: a repair for admins, not something members need. -->
        @if (isAdmin()) {
          <div class="flex flex-wrap items-center gap-3 mt-3">
            <p-button
              [label]="ls.t().stats_recalculate"
              icon="pi pi-refresh"
              size="small"
              severity="secondary"
              [outlined]="true"
              [loading]="recalculating()"
              (onClick)="recalculateStats()"
            ></p-button>
            @if (stats()?.lastStatsRecalculatedAt; as recalculatedAt) {
              <span class="text-sm text-surface-500">{{ ls.t().stats_last_recalculated }} {{ recalculatedAt | friendlyDate }}</span>
            }
          </div>
        }
        @if (canShowYear()) {
          <div class="mt-3"><app-filter-chips [options]="scopeOptions()" [label]="ls.t().stats_scope" [(value)]="scope" /></div>
        }
      </header>

      @if (scope() === 'year' && canShowYear()) {
        @if (yearLoading()) {
          <div class="flex justify-center items-center p-16">
            <p-progress-spinner [ariaLabel]="ls.t().loading"></p-progress-spinner>
          </div>
        } @else if (yearReview(); as y) {
          <section class="grid grid-cols-2 md:grid-cols-4 gap-3" [attr.aria-label]="ls.t().stats_highlights">
            @for (item of yearHighlights(y); track item.label) {
              <div class="p-4 rounded-xl border border-surface-200 dark:border-surface-700 bg-surface-0 dark:bg-surface-900 shadow-sm">
                <div class="flex items-center justify-between gap-2 text-surface-500">
                  <span class="text-sm">{{ item.label }}</span>
                  <i [class]="'pi ' + item.icon + ' text-primary'" aria-hidden="true"></i>
                </div>
                <strong class="block mt-2 text-2xl tabular-nums text-surface-900 dark:text-surface-0">{{ item.value }}</strong>
              </div>
            }
          </section>

          <section class="year-card p-5 rounded-xl border border-surface-200 dark:border-surface-700 bg-surface-0 dark:bg-surface-900">
            <div class="flex flex-wrap items-center justify-between gap-3 mb-5">
              <h2 class="text-xl font-semibold m-0 flex items-center gap-2"><i class="pi pi-calendar text-primary" aria-hidden="true"></i>{{ ls.t().stats_year_title }}</h2>
              @if (yearInReviewLink()) {
                <a routerLink="/jaaroverzicht" class="text-primary text-sm font-medium">{{ ls.translate('yir_menu', { year: yearInReviewLink() ?? '' }) }}</a>
              }
            </div>
            <dl class="stat-list">
              <div><dt>{{ ls.t().stats_year_items }}</dt><dd>{{ y.totalItems | number }}</dd></div>
              <div><dt>{{ ls.t().stats_total_orders }}</dt><dd>{{ y.totalOrders | number }}</dd></div>
              <div><dt>{{ ls.t().stats_total_spent }}</dt><dd>{{ y.totalSpent | currency:'EUR':'symbol':'1.2-2' }}</dd></div>
              <div><dt>{{ ls.t().stats_total_top_up }}</dt><dd>{{ y.totalTopUp | currency:'EUR':'symbol':'1.2-2' }}</dd></div>
              <div><dt>{{ ls.t().stats_year_active_days }}</dt><dd>{{ y.activeDays | number }}</dd></div>
              <div><dt>{{ ls.t().stats_year_favourite }}</dt><dd>{{ y.topProducts[0]?.name ?? ls.t().stats_year_none }}</dd></div>
              <div><dt>{{ ls.t().stats_year_busiest }}</dt><dd>{{ y.busiestEvening ? (y.busiestEvening.date | date:'EEEE d MMMM') : ls.t().stats_year_none }}</dd></div>
              <div><dt>{{ ls.t().stats_year_events }}</dt><dd>{{ y.eventsAttended | number }}</dd></div>
              <div><dt>{{ ls.t().stats_year_rank }}</dt><dd>{{ y.rank ? ls.translate('stats_year_rank_value', { rank: y.rank, count: y.rankOf }) : ls.t().stats_year_none }}</dd></div>
            </dl>
          </section>
        } @else {
          <p class="text-surface-500">{{ ls.t().stats_year_failed }}</p>
        }
      } @else if (loading()) {
        <div class="flex justify-center items-center p-16">
          <p-progress-spinner [ariaLabel]="ls.t().loading"></p-progress-spinner>
        </div>
      } @else if (stats(); as s) {
        <section class="grid grid-cols-2 md:grid-cols-4 gap-3" [attr.aria-label]="ls.t().stats_highlights">
          @for (item of highlights(s); track item.label) {
            <div class="p-4 rounded-xl border border-surface-200 dark:border-surface-700 bg-surface-0 dark:bg-surface-900 shadow-sm">
              <div class="flex items-center justify-between gap-2 text-surface-500">
                <span class="text-sm">{{ item.label }}</span>
                <i [class]="'pi ' + item.icon + ' text-primary'" aria-hidden="true"></i>
              </div>
              <strong class="block mt-2 text-2xl tabular-nums text-surface-900 dark:text-surface-0">{{ item.value }}</strong>
            </div>
          }
        </section>

        <section class="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <div class="p-5 rounded-xl border border-surface-200 dark:border-surface-700 bg-surface-0 dark:bg-surface-900">
            <h2 class="text-xl font-semibold mt-0 mb-5 flex items-center gap-2"><i class="pi pi-shopping-cart text-primary" aria-hidden="true"></i>{{ ls.t().stats_orders_and_saldo }}</h2>
            <dl class="stat-list">
              <div><dt>{{ ls.t().stats_total_orders }}</dt><dd>{{ s.totalOrders | number }}</dd></div>
              <div><dt>{{ ls.t().stats_items_bought }}</dt><dd>{{ s.totalItemsBought | number }}</dd></div>
              <div><dt>{{ ls.t().stats_total_spent }}</dt><dd>{{ s.totalSpent | currency:'EUR':'symbol':'1.2-2' }}</dd></div>
              <div><dt>{{ ls.t().stats_total_top_up }}</dt><dd>{{ s.totalTopUp | currency:'EUR':'symbol':'1.2-2' }}</dd></div>
              <div><dt>{{ ls.t().stats_max_top_up }}</dt><dd>{{ s.maxSingleTopUp | currency:'EUR':'symbol':'1.2-2' }}</dd></div>
              <div><dt>{{ ls.t().stats_max_orders_per_hour }}</dt><dd>{{ s.maxOrdersPerHour | number }}</dd></div>
            </dl>
          </div>

          <div class="p-5 rounded-xl border border-surface-200 dark:border-surface-700 bg-surface-0 dark:bg-surface-900">
            <h2 class="text-xl font-semibold mt-0 mb-5 flex items-center gap-2"><i class="pi pi-users text-primary" aria-hidden="true"></i>{{ ls.t().stats_community }}</h2>
            <dl class="stat-list">
              <div><dt>{{ ls.t().stats_quotes_posted }}</dt><dd>{{ s.quoteCount | number }}</dd></div>
              <div><dt>{{ ls.t().stats_quote_votes_given }}</dt><dd>{{ s.quoteVotesGiven | number }}</dd></div>
              <div><dt>{{ ls.t().stats_quote_votes_received }}</dt><dd>{{ s.quoteVotesReceived | number }}</dd></div>
              <div><dt>{{ ls.t().stats_reactions }}</dt><dd>{{ s.reactionCount | number }}</dd></div>
              <div><dt>{{ ls.t().stats_current_streak }}</dt><dd>{{ ls.translate('stats_days', { count: s.currentStreak }) }}</dd></div>
              <div><dt>{{ ls.t().stats_member_since }}</dt><dd>{{ isDateUnset(s.membershipStartDate) ? ls.t().stats_not_yet : (s.membershipStartDate | date:'d MMMM y') }}</dd></div>
            </dl>
          </div>

          <div class="p-5 rounded-xl border border-surface-200 dark:border-surface-700 bg-surface-0 dark:bg-surface-900">
            <h2 class="text-xl font-semibold mt-0 mb-5 flex items-center gap-2"><i class="pi pi-stopwatch text-primary" aria-hidden="true"></i>{{ ls.t().stats_records }}</h2>
            <dl class="stat-list">
              <div><dt>{{ ls.t().stats_min_between_orders }}</dt><dd>{{ minutes(s.minMinutesBetweenOrders) }}</dd></div>
              <div><dt>{{ ls.t().stats_min_between_top_ups }}</dt><dd>{{ minutes(s.minMinutesBetweenTopUp) }}</dd></div>
              <div><dt>{{ ls.t().stats_last_activity }}</dt><dd>{{ isDateUnset(s.lastActivityDate) ? ls.t().stats_not_yet : (s.lastActivityDate | friendlyDate) }}</dd></div>
              <div><dt>{{ ls.t().stats_last_order }}</dt><dd>{{ isDateUnset(s.lastOrderDate) ? ls.t().stats_not_yet : (s.lastOrderDate | friendlyDate) }}</dd></div>
              <div><dt>{{ ls.t().stats_last_top_up }}</dt><dd>{{ isDateUnset(s.lastTopUpDate) ? ls.t().stats_not_yet : (s.lastTopUpDate | friendlyDate) }}</dd></div>
            </dl>
          </div>

          @if (achievementsOn()) {
            <div class="p-5 rounded-xl border border-surface-200 dark:border-surface-700 bg-surface-0 dark:bg-surface-900">
              <div class="flex items-center justify-between gap-3 mb-5">
                <h2 class="text-xl font-semibold m-0 flex items-center gap-2"><i class="pi pi-trophy text-primary" aria-hidden="true"></i>{{ ls.t().stats_achievements }}</h2>
                <a routerLink="/achievements" class="text-primary text-sm font-medium">{{ ls.t().stats_see_all }}</a>
              </div>
              @if (achievements().length) {
                <div class="flex flex-wrap gap-3">
                  @for (achievement of achievements(); track achievement.id) {
                    <a [routerLink]="['/achievements', achievement.achievementId]" class="achievement flex items-center gap-2 p-2 rounded-lg border border-surface-200 dark:border-surface-700 hover:border-primary transition-colors">
                      @if (achievement.imageUrl) {
                        <img [src]="achievement.imageUrl | resolveApiUrl" alt="" class="w-10 h-10 object-contain" />
                      } @else {
                        <i class="pi pi-verified text-2xl text-primary" aria-hidden="true"></i>
                      }
                      <span class="text-sm font-medium">{{ achievement.achievementName }}</span>
                    </a>
                  }
                </div>
              } @else {
                <p class="text-surface-500 m-0">{{ ls.t().stats_no_achievements }}</p>
              }
            </div>
          }
        </section>
      } @else {
        <p class="text-surface-500">{{ ls.t().stats_load_failed }}</p>
      }
    </div>
  `,
  styles: [`
    .stat-list { display: flex; flex-direction: column; gap: .75rem; margin: 0; }
    .stat-list > div { display: flex; justify-content: space-between; gap: 1rem; padding-bottom: .75rem; border-bottom: 1px solid var(--p-surface-200); }
    .stat-list > div:last-child { border-bottom: 0; padding-bottom: 0; }
    .stat-list dt { color: var(--p-text-muted-color); }
    .stat-list dd { margin: 0; text-align: right; font-weight: 700; font-variant-numeric: tabular-nums; color: var(--p-text-color); }
    .achievement { color: var(--p-text-color); text-decoration: none; }
    :host-context(.dark) .stat-list > div { border-color: var(--p-surface-700); }
  `],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class StatsComponent {
  private readonly authService = inject(AuthService);
  private readonly userService = inject(ApplicationUserService);
  private readonly messageService = inject(MessageService);
  private readonly achievementService = inject(AchievementService);
  private readonly route = inject(ActivatedRoute);
  private readonly requestedUserId = toSignal(
    this.route.queryParamMap.pipe(map(params => params.get('userId'))),
    { initialValue: this.route.snapshot.queryParamMap.get('userId') }
  );
  readonly ls = inject(LanguageService);
  private readonly locale = inject(LOCALE_ID);
  readonly stats = signal<UserStat | null>(null);
  readonly achievements = signal<AchievementEntry[]>([]);
  /** Achievements can be switched off (Globale instellingen → Functies). */
  readonly achievementsOn = computed(() => !(this.authService.currentUser()?.disabledFeatures ?? []).includes('achievements'));
  readonly loading = signal(true);
  readonly recalculating = signal(false);
  readonly viewingOwnStats = signal(true);
  readonly displayedUserName = signal<string | null>(null);
  private readonly displayedUserId = signal<string | null>(null);
  private readonly yearInReview = inject(YearInReviewService);

  /** "Dit jaar" or "Altijd"; this year's numbers only exist for your own statistics. */
  readonly scope = signal<StatsScope>('all');
  readonly yearReview = signal<YearInReviewDto | null>(null);
  readonly yearLoading = signal(false);
  private yearRequested = false;

  readonly canShowYear = computed(() => this.viewingOwnStats() && hasYearInReview(this.authService.currentUser()?.roles));

  readonly scopeOptions = computed<FilterChipOption<StatsScope>[]>(() => [
    { value: 'all', label: this.ls.t().stats_scope_all },
    { value: 'year', label: this.ls.t().stats_scope_year },
  ]);

  /** The Jaaroverzicht's year, when it can be opened. */
  readonly yearInReviewLink = computed(() => {
    const status = this.yearInReview.status();
    return status?.available ? (status.year ?? null) : null;
  });

  constructor() {
    effect(() => {
      const user = this.authService.currentUser();
      if (!user) return;

      const requestedUserId = this.requestedUserId();
      const isAdmin = user.roles?.includes('Admin') ?? false;
      const userId = isAdmin && requestedUserId ? requestedUserId : user.id;
      this.displayedUserId.set(userId);
      this.viewingOwnStats.set(userId === user.id);
      this.load(userId, userId !== user.id);
    });
    // This year's numbers load the first time "Dit jaar" is chosen.
    effect(() => {
      if (this.scope() === 'year' && this.canShowYear() && !this.yearRequested) {
        this.yearRequested = true;
        this.loadYear();
      }
    });
  }

  private loadYear(): void {
    this.yearLoading.set(true);
    this.yearInReview.getReview(new Date().getFullYear()).subscribe({
      next: review => { this.yearReview.set(review); this.yearLoading.set(false); },
      error: () => { this.yearReview.set(null); this.yearLoading.set(false); this.yearRequested = false; },
    });
  }

  yearHighlights(review: YearInReviewDto): { label: string; value: string | number; icon: string }[] {
    return [
      { label: this.ls.t().stats_orders, value: review.totalOrders, icon: 'pi-shopping-cart' },
      { label: this.ls.t().stats_spent, value: formatCurrency(review.totalSpent, this.locale, '€', 'EUR', '1.2-2'), icon: 'pi-wallet' },
      { label: this.ls.t().stats_year_longest_streak, value: this.ls.translate(review.longestStreak === 1 ? 'yir_share_streak_one' : 'yir_share_streak_value', { count: review.longestStreak }), icon: 'pi-bolt' },
      { label: this.ls.t().stats_year_events, value: review.eventsAttended, icon: 'pi-calendar' }
    ];
  }

  private load(userId: string, loadUserName: boolean): void {
    this.loading.set(true);
    this.displayedUserName.set(null);
    this.userService.getUserStats(userId).subscribe({ next: stats => { this.stats.set(stats); this.loading.set(false); }, error: () => this.loading.set(false) });
    if (this.achievementsOn()) this.achievementService.getAchievementEntries(userId).subscribe({ next: entries => this.achievements.set(entries), error: () => this.achievements.set([]) });
    if (loadUserName) {
      this.userService.getUser(userId).subscribe({ next: user => this.displayedUserName.set(user.fullName) });
    }
  }

  readonly isAdmin = computed(() => this.authService.currentUser()?.roles?.includes('Admin') ?? false);

  /** Only admins recalculate: the numbers are kept up to date as orders come in; this rebuilds them after a fix. */
  recalculateStats(): void {
    const userId = this.displayedUserId();
    if (!userId || !this.isAdmin()) return;

    this.recalculating.set(true);
    this.userService.recalculateUserStats(userId).subscribe({
      next: stats => {
        this.stats.set(stats);
        this.recalculating.set(false);
        this.messageService.add({ severity: 'success', summary: this.ls.t().stats_recalculated, detail: this.ls.t().stats_recalculated_detail });
      },
      error: response => {
        this.recalculating.set(false);
        this.messageService.add({
          severity: 'error',
          summary: this.ls.t().stats_recalculate_failed,
          detail: response.status === 429 ? this.ls.t().stats_recalculate_rate_limited : this.ls.t().stats_recalculate_failed_detail
        });
      }
    });
  }

  highlights(stats: UserStat): { label: string; value: string | number; icon: string }[] {
    return [
      { label: this.ls.t().stats_orders, value: stats.totalOrders, icon: 'pi-shopping-cart' },
      { label: this.ls.t().stats_spent, value: formatCurrency(stats.totalSpent, this.locale, '€', 'EUR', '1.2-2'), icon: 'pi-wallet' },
      { label: this.ls.t().stats_streak, value: this.ls.translate('stats_days', { count: stats.currentStreak }), icon: 'pi-bolt' },
      { label: this.ls.t().stats_achievements_short, value: this.achievements().length, icon: 'pi-trophy' }
    ];
  }

  minutes(value: number): string {
    if (value === 2147483647) return this.ls.t().stats_no_data;
    // 2880 min. reads as nothing; show hours or days once it is that long
    if (value >= 1440) return this.ls.translate('stats_days', { count: Math.round(value / 1440) });
    if (value >= 120) return this.ls.translate('stats_hours', { count: Math.round(value / 60) });
    return this.ls.translate('stats_minutes', { count: value });
  }

  isDateUnset(value?: string): boolean {
    return !value || value.startsWith('0001-01-01') || new Date(value).getUTCFullYear() === 1;
  }
}
