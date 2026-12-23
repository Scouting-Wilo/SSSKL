import { Component, ChangeDetectionStrategy, computed, inject, signal } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { SelectModule } from '@openng/optimus-ui/select';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { AvatarModule } from '@openng/optimus-ui/avatar';
import { SkeletonModule } from '@openng/optimus-ui/skeleton';
import { Observable, finalize } from 'rxjs';
import { LeaderboardService } from './services/leaderboard.service';
import { ProductService } from '../pos/services/product.service';
import { LeaderboardEntryDto } from '../../core/models/leaderboard.model';
import { ProductDto } from '../../core/models/product.model';
import { LanguageService } from '../../core/services/language.service';
import { ResolveApiUrlPipe } from '../../shared/pipes/resolve-api-url.pipe';
import { UserProfileDrawerService } from '../../core/services/user-profile-drawer.service';
import { AuthService } from '../../core/auth/auth.service';
import { FilterChipOption, FilterChipsComponent } from '../../shared/components/filter-chips/filter-chips.component';
import { LoadErrorComponent } from '../../shared/components/load-error/load-error.component';

export type LeaderboardPeriod = '12h' | 'month' | 'all';

/**
 * One product's ranking for one period at a time, picked with chips like the app's Leaderboard page (which also
 * starts on the last 12 hours). The signed-in member's row is highlighted.
 */
@Component({
  selector: 'app-leaderboard',
  imports: [NgTemplateOutlet, FormsModule, SelectModule, ButtonModule, CardModule, AvatarModule, SkeletonModule, ResolveApiUrlPipe,
    FilterChipsComponent, LoadErrorComponent],
  template: `
    <div class="flex flex-col gap-6 px-4 pb-8 max-w-3xl mx-auto">
      <div class="flex justify-between items-center">
        <h1 class="text-2xl font-bold m-0 text-surface-900 dark:text-surface-0">{{ ls.t().leaderboard }}</h1>
        <p-button icon="pi pi-refresh" [rounded]="true" (onClick)="refresh()" [loading]="loading()" [ariaLabel]="ls.t().refresh" />
      </div>

      <div class="flex flex-col gap-3">
        <div class="flex flex-col gap-2">
          <label for="product-select" class="text-surface-600 dark:text-surface-400 font-medium">{{ ls.t().select_product }}</label>
          <p-select
            inputId="product-select"
            [options]="products()"
            [ngModel]="selectedProduct()"
            (ngModelChange)="selectProduct($event)"
            optionLabel="name"
            [placeholder]="ls.t().select_product"
            class="w-full md:w-80"
          />
        </div>
        <app-filter-chips [options]="periodOptions()" [label]="ls.t().leaderboard_period" [value]="period()"
          (valueChange)="setPeriod($event)" />
      </div>

      <p-card>
        @if (loadError()) {
          <app-load-error [retrying]="loading()" (retry)="refresh()" />
        } @else if (loading() && entries().length === 0) {
          <div class="flex flex-col gap-3" aria-busy="true" [attr.aria-label]="ls.t().loading">
            @for (i of [1, 2, 3, 4]; track i) { <p-skeleton height="3rem" borderRadius="0.75rem" /> }
          </div>
        } @else if (entries().length === 0) {
          <p class="m-0 text-surface-600 dark:text-surface-400 italic">{{ ls.t().no_purchases_period }}</p>
        } @else {
          <ol class="list-none m-0 p-0 flex flex-col gap-1" [attr.aria-label]="periodLabel()">
            @for (entry of entries(); track entry.userId) {
              <li class="rank-row" [class.is-me]="entry.userId === myId()" [attr.aria-current]="entry.userId === myId() ? 'true' : null">
                <span class="rank" [class.medal]="entry.position <= 3" [attr.data-position]="entry.position">
                  <span class="sr-only">{{ ls.t().rank }} </span>{{ entry.position }}
                </span>
                @if (authService.isAuthenticated()) {
                  <button type="button" class="member-link flex-1 min-w-0" (click)="drawerService.open(entry.userId)"
                    [attr.aria-label]="ls.translate('open_profile_of', { name: entry.fullName })">
                    <ng-container *ngTemplateOutlet="who; context: { $implicit: entry }" />
                  </button>
                } @else {
                  <span class="flex flex-1 min-w-0 items-center gap-3">
                    <ng-container *ngTemplateOutlet="who; context: { $implicit: entry }" />
                  </span>
                }
                <span class="font-semibold tabular-nums">{{ entry.amount }}</span>
              </li>
            }
          </ol>
        }
      </p-card>
    </div>

    <ng-template #who let-entry>
      <p-avatar class="flex-shrink-0" [image]="(entry.profilePictureUrl | resolveApiUrl) || undefined"
        [label]="!entry.profilePictureUrl ? entry.fullName.substring(0, 1) : undefined" shape="circle" aria-hidden="true" />
      <span class="truncate font-medium">{{ entry.fullName }}</span>
      @if (entry.userId === myId()) {
        <span class="me-tag">{{ ls.t().leaderboard_you }}</span>
      }
    </ng-template>
  `,
  styles: `
    :host { display: block; padding-top: 1rem; }
    .rank-row { display: flex; align-items: center; gap: .75rem; padding: .5rem .75rem; border-radius: .75rem; }
    .rank-row.is-me { background: var(--p-primary-50); box-shadow: inset 0 0 0 1px var(--p-primary-300); }
    :host-context(.dark) .rank-row.is-me { background: color-mix(in srgb, var(--p-primary-500) 18%, transparent); box-shadow: inset 0 0 0 1px var(--p-primary-700); }
    .rank { width: 2rem; height: 2rem; flex: none; display: inline-flex; align-items: center; justify-content: center;
      border-radius: 999px; font-weight: 700; font-variant-numeric: tabular-nums; color: var(--p-surface-600); }
    :host-context(.dark) .rank { color: var(--p-surface-300); }
    .rank.medal, :host-context(.dark) .rank.medal { color: #1f2937; }
    .rank[data-position='1'] { background: #fcd34d; }
    .rank[data-position='2'] { background: #d1d5db; }
    .rank[data-position='3'] { background: #fdba74; }
    .me-tag { flex: none; font-size: .75rem; font-weight: 700; padding: .1rem .5rem; border-radius: 999px;
      background: var(--p-primary-500); color: var(--p-primary-contrast-color, #fff); }
    .sr-only { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class LeaderboardComponent {
  private readonly leaderboardService = inject(LeaderboardService);
  private readonly productService = inject(ProductService);
  protected readonly drawerService = inject(UserProfileDrawerService);
  protected readonly authService = inject(AuthService);
  protected readonly ls = inject(LanguageService);

  readonly products = signal<ProductDto[]>([]);
  readonly selectedProduct = signal<ProductDto | null>(null);
  readonly period = signal<LeaderboardPeriod>('12h');
  readonly entries = signal<LeaderboardEntryDto[]>([]);
  readonly loading = signal(false);
  readonly loadError = signal(false);

  readonly myId = computed(() => this.authService.currentUser()?.id ?? null);

  readonly periodOptions = computed<FilterChipOption<LeaderboardPeriod>[]>(() => {
    const t = this.ls.t();
    return [
      { value: '12h', label: t.leaderboard_12h },
      { value: 'month', label: t.leaderboard_this_month },
      { value: 'all', label: t.leaderboard_all_time },
    ];
  });

  readonly periodLabel = computed(() => this.periodOptions().find(o => o.value === this.period())?.label ?? '');

  /** Answers that arrive after the product or period changed are dropped. */
  private request = 0;

  constructor() {
    this.loadProducts();
  }

  loadProducts(): void {
    this.loading.set(true);
    this.productService.getProducts(0, 1000, true).subscribe({
      next: (data) => {
        const productList = data as ProductDto[];
        this.products.set(productList);
        if (productList.length > 0) {
          this.selectedProduct.set(productList[0]);
          this.refresh();
        } else {
          this.loading.set(false);
        }
      },
      error: () => {
        this.loading.set(false);
        this.loadError.set(true);
      },
    });
  }

  selectProduct(product: ProductDto | null): void {
    this.selectedProduct.set(product);
    this.refresh();
  }

  setPeriod(period: LeaderboardPeriod): void {
    if (period === this.period()) return;
    this.period.set(period);
    this.refresh();
  }

  refresh(): void {
    const product = this.selectedProduct();
    if (!product) {
      // The products themselves failed: try those again.
      if (this.products().length === 0) this.loadProducts();
      return;
    }
    const request = ++this.request;
    this.loading.set(true);
    this.query(product.id, this.period())
      .pipe(finalize(() => { if (request === this.request) this.loading.set(false); }))
      .subscribe({
        next: (entries) => {
          if (request !== this.request) return;
          this.entries.set(entries);
          this.loadError.set(false);
        },
        error: () => {
          if (request !== this.request) return;
          this.entries.set([]);
          this.loadError.set(true);
        },
      });
  }

  private query(productId: string, period: LeaderboardPeriod): Observable<LeaderboardEntryDto[]> {
    switch (period) {
      case 'month': return this.leaderboardService.getMonthlyLeaderboard(productId);
      case 'all': return this.leaderboardService.getLeaderboard(productId);
      default: return this.leaderboardService.get12HourLeaderboard(productId);
    }
  }
}
