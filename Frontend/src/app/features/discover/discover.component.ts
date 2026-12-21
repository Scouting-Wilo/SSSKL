import { ChangeDetectionStrategy, Component, ElementRef, OnInit, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { NgOptimizedImage } from '@angular/common';
import { RouterLink } from '@angular/router';
import { AppFeature, FeatureSwitchService } from '../../core/services/feature-switches';
import { ButtonModule } from '@openng/optimus-ui/button';
import { catchError, map, of } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { APP_STORE_URL, PLAY_STORE_URL } from '../../core/config/app-stores';
import { LanguageService } from '../../core/services/language.service';
import { OnboardingCardComponent } from '../onboarding/onboarding-card.component';
import { FeatureTourService } from './feature-tour.service';

/** A colour per tile; the pairs keep AA contrast in light and dark mode. */
type Accent = 'amber' | 'emerald' | 'sky' | 'violet' | 'rose' | 'teal' | 'orange' | 'indigo';

export interface DiscoverFeature {
  id: string;
  icon: string;
  title: string;
  description: string;
  path: string;
  queryParams?: Record<string, string>;
  accent: Accent;
}

const ACCENTS: Record<Accent, string> = {
  amber: 'bg-amber-100 text-amber-800 dark:bg-amber-400/15 dark:text-amber-300',
  emerald: 'bg-emerald-100 text-emerald-800 dark:bg-emerald-400/15 dark:text-emerald-300',
  sky: 'bg-sky-100 text-sky-800 dark:bg-sky-400/15 dark:text-sky-300',
  violet: 'bg-violet-100 text-violet-800 dark:bg-violet-400/15 dark:text-violet-300',
  rose: 'bg-rose-100 text-rose-800 dark:bg-rose-400/15 dark:text-rose-300',
  teal: 'bg-teal-100 text-teal-800 dark:bg-teal-400/15 dark:text-teal-300',
  orange: 'bg-orange-100 text-orange-800 dark:bg-orange-400/15 dark:text-orange-300',
  indigo: 'bg-indigo-100 text-indigo-800 dark:bg-indigo-400/15 dark:text-indigo-300',
};

/**
 * "Ontdek SSSKL": everything a member can do, as tiles that lead to each feature, with the onboarding checklist
 * on top. Opens by itself once (FeatureTourService) and is always in the menu. The mobile app has its own native
 * page for this route (nativePageGuard).
 */
@Component({
  selector: 'app-discover',
  imports: [RouterLink, ButtonModule, NgOptimizedImage, OnboardingCardComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="max-w-5xl mx-auto pb-12 flex flex-col gap-8">
      <!-- Hero -->
      <section class="discover-hero relative overflow-hidden rounded-3xl px-6 py-10 sm:px-10 sm:py-14 text-white shadow-lg"
               aria-labelledby="discover-title">
        <div class="discover-glow" aria-hidden="true"></div>
        <div class="relative flex flex-col sm:flex-row items-start sm:items-center gap-6">
          <img ngSrc="/logo.svg" alt="" width="88" height="88" priority class="rounded-2xl shadow-md bg-white/10 p-1" />
          <div class="flex flex-col gap-2">
            <p class="m-0 uppercase tracking-widest text-xs font-semibold text-white/80">{{ ls.t().discover_kicker }}</p>
            <h1 id="discover-title" class="m-0 text-3xl sm:text-4xl font-bold leading-tight">{{ ls.t().discover_title }}</h1>
            <p class="m-0 text-base sm:text-lg text-white/90 max-w-2xl">{{ greeting() }}</p>
          </div>
        </div>
        <div class="relative mt-8 flex flex-wrap gap-3">
          @if (isMember()) {
          <a routerLink="/pos" class="discover-cta inline-flex items-center gap-2 rounded-full bg-white text-surface-900 font-semibold px-5 py-2.5 no-underline shadow-sm">
            <i class="pi pi-shopping-cart" aria-hidden="true"></i>{{ ls.t().discover_start }}
          </a>
          }
          <!-- A button, not href="#...": with <base href="/"> a fragment link loads /#... and restarts the app. -->
          <button type="button" (click)="browseFeatures()" class="inline-flex items-center gap-2 rounded-full border border-white/60 bg-transparent text-white font-semibold text-base px-5 py-2.5 cursor-pointer hover:bg-white/10">
            {{ ls.t().discover_browse }}<i class="pi pi-arrow-down" aria-hidden="true"></i>
          </button>
        </div>
      </section>

      <!-- Onboarding checklist (members) -->
      <app-onboarding-card [inPage]="true" />

      <!-- Features -->
      <section id="discover-features" aria-labelledby="discover-features-title" class="scroll-mt-20">
        <h2 id="discover-features-title" tabindex="-1" class="text-xl font-semibold mt-0 mb-4">{{ ls.t().discover_features_title }}</h2>
        <ul class="list-none m-0 p-0 grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
          @for (feature of features(); track feature.id; let i = $index) {
            <li class="discover-tile" [style.animation-delay.ms]="i * 40">
              <a [routerLink]="feature.path" [queryParams]="feature.queryParams"
                 class="group h-full flex flex-col gap-3 p-5 rounded-2xl border border-surface-200 dark:border-surface-700 bg-surface-0 dark:bg-surface-900 text-inherit no-underline transition hover:-translate-y-0.5 hover:shadow-md hover:border-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary">
                <span [class]="'inline-flex items-center justify-center w-12 h-12 rounded-xl ' + accent(feature.accent)">
                  <i [class]="'pi ' + feature.icon + ' text-2xl'" aria-hidden="true"></i>
                </span>
                <span class="font-semibold text-lg">{{ feature.title }}</span>
                <span class="text-sm text-surface-600 dark:text-surface-300 grow">{{ feature.description }}</span>
                <span class="inline-flex items-center gap-1 text-sm font-medium text-primary" aria-hidden="true">
                  {{ ls.t().discover_open }}<i class="pi pi-arrow-right text-xs transition-transform group-hover:translate-x-0.5"></i>
                </span>
              </a>
            </li>
          }
        </ul>
      </section>

      <!-- The app -->
      <section class="rounded-3xl p-6 sm:p-8 bg-surface-50 dark:bg-surface-800 border border-surface-200 dark:border-surface-700 flex flex-col sm:flex-row gap-6 items-start sm:items-center"
               aria-labelledby="discover-app-title">
        <span class="inline-flex items-center justify-center w-14 h-14 shrink-0 rounded-2xl bg-primary text-primary-contrast">
          <i class="pi pi-mobile text-2xl" aria-hidden="true"></i>
        </span>
        <div class="flex flex-col gap-1 grow">
          <h2 id="discover-app-title" class="m-0 text-xl font-semibold">{{ ls.t().discover_app_title }}</h2>
          <p class="m-0 text-surface-600 dark:text-surface-300">{{ ls.t().discover_app_desc }}</p>
        </div>
        <div class="flex flex-wrap gap-2">
          @if (appStoreUrl) {
            <a [href]="appStoreUrl" target="_blank" rel="noopener" class="inline-flex items-center gap-2 rounded-full bg-surface-900 dark:bg-surface-0 text-surface-0 dark:text-surface-900 font-medium px-4 py-2 no-underline">
              <i class="pi pi-apple" aria-hidden="true"></i>App Store
            </a>
          }
          <a [href]="playStoreUrl" target="_blank" rel="noopener" class="inline-flex items-center gap-2 rounded-full bg-surface-900 dark:bg-surface-0 text-surface-0 dark:text-surface-900 font-medium px-4 py-2 no-underline">
            <i class="pi pi-android" aria-hidden="true"></i>Google Play
          </a>
        </div>
      </section>
    </div>
  `,
  styles: `
    :host { display: block; }
    .discover-hero {
      background: linear-gradient(135deg, var(--p-primary-600), var(--p-primary-800) 60%, var(--p-primary-950));
    }
    .discover-glow {
      position: absolute;
      inset: -40% -10% auto auto;
      width: 28rem;
      height: 28rem;
      border-radius: 9999px;
      background: radial-gradient(closest-side, rgb(255 255 255 / 0.22), transparent);
      pointer-events: none;
    }
    .discover-cta:hover { background: rgb(255 255 255 / 0.9); }
    .discover-tile { animation: discover-rise 0.35s ease-out both; }
    @keyframes discover-rise {
      from { opacity: 0; transform: translateY(8px); }
      to { opacity: 1; transform: none; }
    }
    @media (prefers-reduced-motion: reduce) {
      .discover-tile { animation: none; }
      a { transition: none !important; }
    }
  `,
})
export default class DiscoverComponent implements OnInit {
  readonly ls = inject(LanguageService);
  private readonly switches = inject(FeatureSwitchService);
  private readonly auth = inject(AuthService);
  private readonly http = inject(HttpClient);
  private readonly tour = inject(FeatureTourService);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly appStoreUrl = APP_STORE_URL;
  readonly playStoreUrl = PLAY_STORE_URL;

  /** Quotes can be limited to some roles (global setting); probed like the side menu does. */
  readonly canAccessQuotes = signal(false);

  readonly isMember = computed(() => (this.auth.currentUser()?.roles ?? []).includes('User'));

  readonly greeting = computed(() => {
    const name = this.auth.currentUser()?.name?.trim();
    return name
      ? this.ls.translate('discover_intro_named', { name })
      : this.ls.t().discover_intro;
  });

  readonly features = computed<DiscoverFeature[]>(() => {
    const t = this.ls.t();
    const member = this.isMember();
    const all: (DiscoverFeature & { membersOnly?: boolean; quotes?: boolean; feature?: AppFeature })[] = [
      { id: 'pos', icon: 'pi-shopping-cart', title: t.discover_pos, description: t.discover_pos_desc, path: '/pos', accent: 'amber', membersOnly: true },
      { id: 'saldo', icon: 'pi-wallet', title: t.discover_saldo, description: t.discover_saldo_desc, path: '/orders/saldo', accent: 'emerald', membersOnly: true },
      { id: 'transfer', icon: 'pi-send', title: t.discover_transfer, description: t.discover_transfer_desc, path: '/orders/transfer', accent: 'teal', membersOnly: true, feature: 'saldoTransfers' },
      { id: 'orders', icon: 'pi-history', title: t.discover_orders, description: t.discover_orders_desc, path: '/orders/personal', accent: 'orange', membersOnly: true },
      { id: 'events', icon: 'pi-calendar', title: t.discover_events, description: t.discover_events_desc, path: '/events', accent: 'sky', feature: 'events' },
      { id: 'quotes', icon: 'pi-comment', title: t.discover_quotes, description: t.discover_quotes_desc, path: '/quotes', accent: 'violet', quotes: true, feature: 'quotes' },
      { id: 'leaderboard', icon: 'pi-chart-bar', title: t.discover_leaderboard, description: t.discover_leaderboard_desc, path: '/leaderboard', accent: 'rose' },
      { id: 'achievements', icon: 'pi-verified', title: t.discover_achievements, description: t.discover_achievements_desc, path: '/achievements', accent: 'indigo', feature: 'achievements' },
      { id: 'stats', icon: 'pi-chart-line', title: t.discover_stats, description: t.discover_stats_desc, path: '/stats', accent: 'teal', membersOnly: true },
      { id: 'users', icon: 'pi-users', title: t.discover_users, description: t.discover_users_desc, path: '/users', accent: 'sky' },
      { id: 'notifications', icon: 'pi-bell', title: t.discover_notifications, description: t.discover_notifications_desc, path: '/notifications', accent: 'amber' },
      { id: 'passkey', icon: 'pi-key', title: t.discover_passkeys, description: t.discover_passkeys_desc, path: '/settings', queryParams: { tab: 'security' }, accent: 'emerald' },
    ];
    return all
      .filter(f => (!f.membersOnly || member) && (!f.quotes || this.canAccessQuotes()))
      .filter(f => !f.feature || this.switches.isEnabled(f.feature))
      .map(({ membersOnly: _m, quotes: _q, feature: _f, ...feature }) => feature);
  });

  ngOnInit(): void {
    this.tour.markSeen();
    this.http.get('/api/v1/quote', { params: { skip: '0', take: '1' } }).pipe(
      map(() => true),
      // 403: limited to other roles. Anything else (offline, ...) shows the tile; the page explains itself.
      catchError(err => of(err?.status !== 403)),
    ).subscribe(ok => this.canAccessQuotes.set(ok));
  }

  /** Scrolls to the feature tiles and moves focus there, without touching the URL. */
  browseFeatures(): void {
    const title = this.host.nativeElement.querySelector<HTMLElement>('#discover-features-title');
    if (!title) return;
    const reduceMotion = globalThis.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false;
    title.closest('section')?.scrollIntoView?.({ behavior: reduceMotion ? 'auto' : 'smooth', block: 'start' });
    title.focus({ preventScroll: true });
  }

  accent(accent: Accent): string {
    return ACCENTS[accent];
  }
}
