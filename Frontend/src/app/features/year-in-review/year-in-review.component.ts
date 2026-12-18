import { ChangeDetectionStrategy, Component, DestroyRef, LOCALE_ID, computed, effect, inject, signal, untracked } from '@angular/core';
import { formatCurrency, formatDate, formatNumber } from '@angular/common';
import { RouterLink } from '@angular/router';
import { ButtonModule } from '@openng/optimus-ui/button';
import { ProgressSpinnerModule } from '@openng/optimus-ui/progressspinner';
import { AuthService } from '../../core/auth/auth.service';
import { EmbeddedService } from '../../core/services/embedded.service';
import { LanguageService } from '../../core/services/language.service';
import { YearInReviewDto, YearInReviewStatusDto } from '../../core/models/year-in-review.model';
import { ResolveApiUrlPipe } from '../../shared/pipes/resolve-api-url.pipe';
import { YearInReviewService } from './services/year-in-review.service';
import { ShareImageTexts, renderShareImage, shareFileName } from './share-image';

export type YearInReviewCardKind = 'intro' | 'totals' | 'favourite' | 'streak' | 'busiest' | 'events' | 'quote' | 'rank' | 'empty' | 'outro';

/** Card backgrounds: dark enough for white text (WCAG AA) in both colour modes. */
const THEMES = ['emerald', 'indigo', 'amber', 'rose', 'sky', 'violet'] as const;

interface Card {
  kind: YearInReviewCardKind;
  theme: (typeof THEMES)[number];
}

/** Swipes shorter than this (px) are taps. */
const SWIPE_DISTANCE = 50;

/**
 * The Jaaroverzicht: a member's year as swipeable cards (buttons, arrow keys, swipe) ending in a picture to share.
 * Open from the go-live day admins set for 60 days; admins can always preview it.
 */
@Component({
  selector: 'app-year-in-review',
  imports: [RouterLink, ButtonModule, ProgressSpinnerModule, ResolveApiUrlPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown)': 'onKey($event)' },
  template: `
    <div class="max-w-md mx-auto flex flex-col gap-4">
      @if (loading()) {
        <div class="flex justify-center p-16"><p-progress-spinner [ariaLabel]="ls.t().loading" /></div>
      } @else if (review(); as r) {
        @if (status()?.isPreview) {
          <p class="preview-note m-0 p-3 rounded-xl text-sm bg-surface-100 dark:bg-surface-800 flex gap-2 items-start" role="note">
            <i class="pi pi-eye text-primary mt-0.5" aria-hidden="true"></i>
            <span>{{ previewText() }}</span>
          </p>
        }

        <h1 class="sr-only">{{ ls.translate('yir_menu', { year: r.year }) }}</h1>

        <div class="flex gap-1.5" role="group" [attr.aria-label]="ls.t().yir_cards">
          @for (card of cards(); track card.kind; let i = $index) {
            <button type="button" class="segment flex-1 h-1.5 rounded-full border-0 p-0 cursor-pointer"
                    [class.segment-done]="i <= index()"
                    [attr.aria-label]="ls.translate('yir_card', { n: i + 1, total: cards().length })"
                    [attr.aria-current]="i === index() ? 'step' : null"
                    (click)="go(i)"></button>
          }
        </div>

        @for (card of [current()]; track card.kind) {
          <section class="card relative overflow-hidden rounded-3xl p-7 min-h-[30rem] flex flex-col text-white shadow-lg select-none"
                   [class]="'theme-' + card.theme"
                   [attr.aria-label]="ls.translate('yir_card', { n: index() + 1, total: cards().length })"
                   aria-live="polite"
                   (pointerdown)="pointerDown($event)" (pointerup)="pointerUp($event)">
            <span class="kicker text-sm font-semibold uppercase tracking-wider">{{ ls.translate('yir_kicker', { year: r.year }) }}</span>

            @switch (card.kind) {
              @case ('intro') {
                <div class="my-auto">
                  <h2 class="text-5xl font-extrabold m-0 leading-tight">{{ ls.translate('yir_intro_title', { year: r.year }) }}</h2>
                  <p class="text-xl mt-4 mb-0">{{ ls.translate('yir_intro_text', { name: r.displayName }) }}</p>
                </div>
              }
              @case ('empty') {
                <div class="my-auto">
                  <h2 class="text-4xl font-extrabold m-0 leading-tight">{{ ls.translate('yir_empty_title', { year: r.year }) }}</h2>
                  <p class="text-lg mt-4 mb-0">{{ ls.t().yir_empty_text }}</p>
                </div>
              }
              @case ('totals') {
                <div class="my-auto">
                  <h2 class="text-2xl font-semibold m-0">{{ ls.t().yir_totals_title }}</h2>
                  <p class="big m-0 mt-2 font-extrabold tabular-nums">{{ number(r.totalItems) }}</p>
                  <p class="text-xl m-0 font-semibold">{{ ls.t().yir_items }}</p>
                  <p class="text-lg mt-4 mb-0">{{ ls.translate('yir_totals_text', { orders: number(r.totalOrders), spent: money(r.totalSpent) }) }}</p>
                  <p class="text-lg mt-2 mb-0">{{ ls.translate(r.activeDays === 1 ? 'yir_active_days_one' : 'yir_active_days', { count: r.activeDays }) }}</p>
                </div>
              }
              @case ('favourite') {
                @if (r.topProducts[0]; as top) {
                  <div class="my-auto flex flex-col gap-4">
                    <h2 class="text-2xl font-semibold m-0">{{ ls.t().yir_favourite_title }}</h2>
                    @if (top.imageUrl) {
                      <img [src]="top.imageUrl | resolveApiUrl" alt="" class="w-32 h-32 rounded-2xl object-cover bg-white/10" />
                    }
                    <p class="text-4xl font-extrabold m-0 leading-tight">{{ top.name }}</p>
                    <p class="text-lg m-0">{{ ls.translate('yir_favourite_text', { count: number(top.items), spent: money(top.spent) }) }}</p>
                    @if (r.topProducts.length > 1) {
                      <div>
                        <h3 class="text-sm font-semibold uppercase tracking-wider m-0 mb-2 kicker">{{ ls.t().yir_runner_ups }}</h3>
                        <ol class="m-0 p-0 list-none flex flex-col gap-1" start="2">
                          @for (product of r.topProducts.slice(1); track product.name; let i = $index) {
                            <li class="flex justify-between gap-3 text-lg"><span>{{ i + 2 }}. {{ product.name }}</span><span class="tabular-nums font-semibold">{{ number(product.items) }}×</span></li>
                          }
                        </ol>
                      </div>
                    }
                  </div>
                }
              }
              @case ('streak') {
                <div class="my-auto">
                  <h2 class="text-2xl font-semibold m-0">{{ ls.t().yir_streak_title }}</h2>
                  <p class="big m-0 mt-2 font-extrabold tabular-nums">{{ r.longestStreak }}</p>
                  <p class="text-xl m-0 font-semibold">{{ ls.t()[r.longestStreak === 1 ? 'yir_streak_unit_one' : 'yir_streak_unit'] }}</p>
                  @if (r.longestStreak > 1 && r.longestStreakFrom && r.longestStreakTo) {
                    <p class="text-lg mt-4 mb-0">{{ ls.translate('yir_streak_range', { from: day(r.longestStreakFrom), to: day(r.longestStreakTo) }) }}</p>
                  }
                </div>
              }
              @case ('busiest') {
                @if (r.busiestEvening; as evening) {
                  <div class="my-auto">
                    <h2 class="text-2xl font-semibold m-0">{{ ls.t().yir_busiest_title }}</h2>
                    <p class="text-5xl font-extrabold m-0 mt-3 leading-tight first-letter:uppercase">{{ longDay(evening.date) }}</p>
                    <p class="text-lg mt-4 mb-0">{{ ls.translate('yir_busiest_text', { items: number(evening.items), spent: money(evening.spent) }) }}</p>
                  </div>
                }
              }
              @case ('events') {
                <div class="my-auto">
                  <h2 class="text-2xl font-semibold m-0">{{ ls.t().yir_events_title }}</h2>
                  @if (r.eventsAttended > 0) {
                    <p class="big m-0 mt-2 font-extrabold tabular-nums">{{ r.eventsAttended }}</p>
                    <p class="text-xl m-0 font-semibold">{{ ls.t()[r.eventsAttended === 1 ? 'yir_events_unit_one' : 'yir_events_unit'] }}</p>
                  } @else {
                    <p class="text-2xl mt-4 mb-0 font-semibold">{{ ls.t().yir_events_none }}</p>
                  }
                </div>
              }
              @case ('quote') {
                @if (r.bestQuote; as quote) {
                  <div class="my-auto">
                    <h2 class="text-2xl font-semibold m-0">{{ ls.t().yir_quote_title }}</h2>
                    <blockquote class="m-0 mt-4 text-2xl font-bold leading-snug line-clamp-[8]">“{{ quote.text }}”</blockquote>
                    <p class="text-lg mt-4 mb-0">{{ ls.translate(quote.votes === 1 ? 'yir_quote_votes_one' : 'yir_quote_votes', { count: quote.votes }) }}</p>
                    <a [routerLink]="['/quotes', quote.id]" class="inline-block mt-4 text-white font-semibold underline">{{ ls.t().yir_quote_open }}</a>
                  </div>
                }
              }
              @case ('rank') {
                <div class="my-auto">
                  <h2 class="text-2xl font-semibold m-0">{{ ls.t().yir_rank_title }}</h2>
                  <p class="big m-0 mt-2 font-extrabold tabular-nums">#{{ r.rank }}</p>
                  <p class="text-xl m-0 font-semibold">{{ ls.translate('yir_rank_text', { count: number(r.rankOf) }) }}</p>
                </div>
              }
              @case ('outro') {
                <div class="my-auto flex flex-col gap-4">
                  <h2 class="text-4xl font-extrabold m-0">{{ ls.t().yir_outro_title }}</h2>
                  <p class="text-lg m-0">{{ ls.t().yir_outro_text }}</p>
                  @if (shareUrl(); as url) {
                    <img [src]="url" [alt]="ls.translate('yir_share_alt', { year: r.year, name: r.displayName })"
                         class="share-preview w-48 rounded-xl shadow-md self-center" />
                    @if (embedded) {
                      <p class="text-sm m-0 text-center">{{ ls.t().yir_share_hint_app }}</p>
                    }
                  }
                  <div class="flex flex-wrap gap-2 justify-center">
                    @if (canShare()) {
                      <p-button [label]="ls.t().yir_share" icon="pi pi-share-alt" severity="contrast" [rounded]="true" (onClick)="share()" />
                    }
                    @if (!embedded && shareBlob()) {
                      <p-button [label]="ls.t().yir_download" icon="pi pi-download" severity="contrast" [outlined]="true" [rounded]="true"
                                styleClass="download-button" (onClick)="download()" />
                    }
                  </div>
                </div>
              }
            }
          </section>
        }

        <div class="flex items-center justify-between gap-2">
          <p-button icon="pi pi-arrow-left" [rounded]="true" [text]="true" severity="secondary" [ariaLabel]="ls.t().yir_previous"
                    [disabled]="index() === 0" (onClick)="previous()" />
          <span class="text-sm text-surface-500 tabular-nums">{{ index() + 1 }} / {{ cards().length }}</span>
          <p-button icon="pi pi-arrow-right" [rounded]="true" [text]="true" severity="secondary" [ariaLabel]="ls.t().yir_next"
                    [disabled]="index() === cards().length - 1" (onClick)="next()" />
        </div>
      } @else {
        <div class="text-center p-8 flex flex-col gap-3 items-center">
          <i class="pi pi-calendar text-4xl text-primary" aria-hidden="true"></i>
          <h1 class="text-2xl font-bold m-0">{{ ls.t().yir_page_title }}</h1>
          <p class="text-surface-500 m-0">{{ unavailableText() }}</p>
          <a routerLink="/stats" class="text-primary font-medium">{{ ls.t().yir_to_stats }}</a>
        </div>
      }
    </div>
  `,
  styles: [`
    .big { font-size: 6rem; line-height: 1; }
    .segment { background: var(--p-surface-300); }
    :host-context(.dark) .segment { background: var(--p-surface-600); }
    .segment.segment-done, :host-context(.dark) .segment.segment-done { background: var(--p-primary-color); }
    .kicker { color: rgba(255, 255, 255, .85); }
    .card { touch-action: pan-y; animation: card-in .25s ease-out; }
    .theme-emerald { background: linear-gradient(160deg, #022c22, #065f46 60%, #047857); }
    .theme-indigo { background: linear-gradient(160deg, #1e1b4b, #3730a3 60%, #4338ca); }
    .theme-amber { background: linear-gradient(160deg, #451a03, #92400e 60%, #b45309); }
    .theme-rose { background: linear-gradient(160deg, #4c0519, #9f1239 60%, #be123c); }
    .theme-sky { background: linear-gradient(160deg, #082f49, #075985 60%, #0369a1); }
    .theme-violet { background: linear-gradient(160deg, #2e1065, #5b21b6 60%, #6d28d9); }
    @keyframes card-in { from { opacity: 0; transform: translateX(16px); } to { opacity: 1; transform: none; } }
    @media (prefers-reduced-motion: reduce) { .card { animation: none; } }
  `],
})
export class YearInReviewComponent {
  private readonly service = inject(YearInReviewService);
  private readonly auth = inject(AuthService);
  private readonly locale = inject(LOCALE_ID);
  readonly embedded = inject(EmbeddedService).isEmbedded;
  readonly ls = inject(LanguageService);

  readonly status = signal<YearInReviewStatusDto | null>(null);
  readonly review = signal<YearInReviewDto | null>(null);
  readonly loading = signal(true);
  readonly index = signal(0);
  readonly shareBlob = signal<Blob | null>(null);
  readonly shareUrl = signal<string | null>(null);
  private pointerStartX: number | null = null;

  readonly cards = computed<Card[]>(() => {
    const r = this.review();
    if (!r) return [];
    const kinds: YearInReviewCardKind[] = ['intro'];
    if (r.totalItems === 0) {
      kinds.push('empty');
      if (r.eventsAttended > 0) kinds.push('events');
      if (r.bestQuote) kinds.push('quote');
    } else {
      kinds.push('totals');
      if (r.topProducts.length) kinds.push('favourite');
      kinds.push('streak');
      if (r.busiestEvening) kinds.push('busiest');
      kinds.push('events');
      if (r.bestQuote) kinds.push('quote');
      if (r.rank) kinds.push('rank');
    }
    kinds.push('outro');
    return kinds.map((kind, i) => ({ kind, theme: THEMES[i % THEMES.length] }));
  });

  readonly current = computed(() => this.cards()[this.index()] ?? this.cards()[0]);

  readonly canShare = computed(() => {
    const blob = this.shareBlob();
    if (!blob || typeof navigator === 'undefined' || typeof navigator.canShare !== 'function') return false;
    return navigator.canShare({ files: [this.file(blob)] });
  });

  readonly previewText = computed(() => {
    const liveOn = this.status()?.liveOn;
    return liveOn ? this.ls.translate('yir_preview_live', { date: this.longDay(liveOn) }) : this.ls.t().yir_preview_unscheduled;
  });

  readonly unavailableText = computed(() => {
    const status = this.status();
    if (status?.available && !this.review()) return this.ls.t().yir_load_failed;
    if (status?.liveOn && status.year && status.liveOn > this.todayIso()) {
      return this.ls.translate('yir_not_available_live', { year: status.year, date: this.longDay(status.liveOn) });
    }
    return this.ls.t().yir_not_available;
  });

  constructor() {
    effect(() => {
      if (this.auth.currentUser()?.id) untracked(() => this.load());
    });
    // Draw the share picture when the last card shows.
    effect(() => {
      if (this.current()?.kind === 'outro' && !this.shareBlob()) untracked(() => void this.prepareShareImage());
    });
    inject(DestroyRef).onDestroy(() => {
      const url = this.shareUrl();
      if (url) URL.revokeObjectURL(url);
    });
  }

  private load(): void {
    this.loading.set(true);
    this.service.getStatus().subscribe({
      next: status => {
        this.status.set(status);
        if (!status.available || !status.year) {
          this.loading.set(false);
          return;
        }
        this.service.getReview(status.year).subscribe({
          next: review => { this.review.set(review); this.index.set(0); this.loading.set(false); },
          error: () => this.loading.set(false),
        });
      },
      error: () => this.loading.set(false),
    });
  }

  go(i: number): void {
    this.index.set(Math.max(0, Math.min(i, this.cards().length - 1)));
  }

  next(): void { this.go(this.index() + 1); }

  previous(): void { this.go(this.index() - 1); }

  onKey(event: KeyboardEvent): void {
    if (!this.review()) return;
    const target = event.target;
    if (target instanceof Element && target.closest('input, textarea, select, [contenteditable="true"], [role="dialog"]')) return;
    if (event.key === 'ArrowRight') { this.next(); event.preventDefault(); }
    if (event.key === 'ArrowLeft') { this.previous(); event.preventDefault(); }
  }

  pointerDown(event: PointerEvent): void {
    this.pointerStartX = event.clientX;
  }

  pointerUp(event: PointerEvent): void {
    if (this.pointerStartX === null) return;
    const distance = event.clientX - this.pointerStartX;
    this.pointerStartX = null;
    if (distance <= -SWIPE_DISTANCE) this.next();
    else if (distance >= SWIPE_DISTANCE) this.previous();
  }

  async share(): Promise<void> {
    const blob = this.shareBlob();
    const review = this.review();
    if (!blob || !review) return;
    try {
      await navigator.share({ files: [this.file(blob)], title: this.ls.translate('yir_menu', { year: review.year }) });
    } catch {
      // Cancelled by the user, or the share sheet failed: nothing to do.
    }
  }

  download(): void {
    const url = this.shareUrl();
    const review = this.review();
    if (!url || !review) return;
    const link = document.createElement('a');
    link.href = url;
    link.download = shareFileName(review);
    link.click();
  }

  private async prepareShareImage(): Promise<void> {
    const review = this.review();
    if (!review) return;
    const fontFamily = getComputedStyle(document.body).fontFamily || 'sans-serif';
    const blob = await renderShareImage(this.shareTexts(review), fontFamily);
    if (!blob) return;
    this.shareBlob.set(blob);
    this.shareUrl.set(URL.createObjectURL(blob));
  }

  /** The share picture's texts: the year's highlights. */
  shareTexts(r: YearInReviewDto): ShareImageTexts {
    const t = this.ls.t();
    const stats: { label: string; value: string }[] = [
      { label: t.yir_share_items, value: this.number(r.totalItems) },
      { label: t.yir_share_evenings, value: this.number(r.activeDays) },
    ];
    if (r.topProducts[0]) stats.push({ label: t.yir_share_favourite, value: r.topProducts[0].name });
    stats.push({ label: t.yir_share_streak, value: this.ls.translate(r.longestStreak === 1 ? 'yir_share_streak_one' : 'yir_share_streak_value', { count: r.longestStreak }) });
    stats.push({ label: t.yir_share_events, value: this.number(r.eventsAttended) });
    if (r.rank) stats.push({ label: t.yir_share_rank, value: this.ls.translate('yir_share_rank_value', { rank: r.rank, count: r.rankOf }) });
    return {
      kicker: t.yir_share_kicker,
      title: this.ls.translate('yir_share_title', { year: r.year }),
      name: r.displayName,
      stats,
      footer: typeof location === 'undefined' ? 'SSSKL' : location.host,
    };
  }

  number(value: number): string {
    return formatNumber(value, this.locale, '1.0-0');
  }

  money(value: number): string {
    return formatCurrency(value, this.locale, '€', 'EUR', '1.2-2');
  }

  /** "12 maart" for a yyyy-MM-dd day. */
  day(value: string): string {
    return formatDate(value, 'd MMMM', this.locale);
  }

  /** "vrijdag 12 maart" for a yyyy-MM-dd day. */
  longDay(value: string): string {
    return formatDate(value, 'EEEE d MMMM', this.locale);
  }

  private file(blob: Blob): File {
    const review = this.review();
    return new File([blob], shareFileName({ year: review?.year ?? new Date().getFullYear() }), { type: 'image/png' });
  }

  private todayIso(): string {
    return formatDate(new Date(), 'yyyy-MM-dd', this.locale);
  }
}

export default YearInReviewComponent;
