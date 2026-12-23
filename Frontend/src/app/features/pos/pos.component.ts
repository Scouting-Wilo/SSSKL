import { Component, ChangeDetectionStrategy, DOCUMENT, ElementRef, inject, signal, computed, effect, untracked, viewChild, OnDestroy, OnInit, LOCALE_ID } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Router } from '@angular/router';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { DialogModule } from '@openng/optimus-ui/dialog';
import { ConfirmDialogModule } from '@openng/optimus-ui/confirmdialog';
import { timeout } from 'rxjs';
import { SkeletonModule } from '@openng/optimus-ui/skeleton';
import { OrderService } from '../orders/services/order.service';
import { ApplicationUserDto } from '../../core/models/application-user.model';
import { ProductCategoryDto, ProductDto } from '../../core/models/product.model';
import { OrderInitializeDto, OrderPlacedDto, OrderSubmitDto } from '../../core/models/order.model';
import { AuthService } from '../../core/auth/auth.service';
import { LanguageService } from '../../core/services/language.service';
import { EmbeddedService } from '../../core/services/embedded.service';
import { WakeLockService } from '../../core/services/wake-lock.service';
import { AchievementPopupService } from '../achievements/services/achievement-popup.service';
import { ResolveApiUrlPipe } from '../../shared/pipes/resolve-api-url.pipe';
import { newRequestId } from '../../shared/utils/request-id';
import {
  OfflineOrderQueueService, QueuedOrder, SEND_TIMEOUT_MS, isConnectionError, isFailed, isPending, isStale
} from './services/offline-order-queue.service';
import { OnboardingCardComponent } from '../onboarding/onboarding-card.component';
import { TodayStripComponent } from './today-strip.component';
import { YearInReviewBannerComponent } from '../year-in-review/year-in-review-banner.component';
import { FriendlyDatePipe } from '../../shared/pipes/friendly-date.pipe';

/** Show the people search field once the list no longer fits comfortably on a phone screen. */
const USER_SEARCH_THRESHOLD = 6;
const MIN_AMOUNT = 1;
const MAX_AMOUNT = 99;
/** How long the "in de wachtrij" notice stays after queueing an order. */
const QUEUED_VISIBLE_MS = 10_000;
/** How long the undo button stays after ordering. */
const UNDO_VISIBLE_MS = 10_000;
/** Hide the undo button this long before the server's deadline, for slow connections. */
const UNDO_SAFETY_MS = 15_000;
/** On a kiosk account, the selection is cleared after this long without a touch, for the next person. */
export const KIOSK_RESET_MS = 60_000;
/** On a kiosk account, the live display takes over as a screensaver after this long without a touch. */
export const KIOSK_SCREENSAVER_MS = 120_000;

/** The frequently ordered products first (in that order), then the rest as the API sorted them. */
export function frequentFirst(products: ProductDto[], frequentIds: string[]): ProductDto[] {
  const rank = new Map(frequentIds.map((id, i) => [id, i]));
  const frequent = products.filter(p => rank.has(p.id)).sort((a, b) => rank.get(a.id)! - rank.get(b.id)!);
  return [...frequent, ...products.filter(p => !rank.has(p.id))];
}

/** The category chip that shows every product. */
export const ALL_PRODUCTS = 'all';
/** The category chip for products without a category ("Overig"). */
export const UNCATEGORIZED = 'none';

/** Products in category order (the admin's order), products without a category last; stable within a category. */
export function orderByCategory(products: ProductDto[], categories: ProductCategoryDto[]): ProductDto[] {
  const position = new Map(categories.map((c, i) => [c.id, i]));
  const rank = (p: ProductDto) => (p.categoryId != null && position.has(p.categoryId) ? position.get(p.categoryId)! : categories.length);
  return products
    .map((product, index) => ({ product, index }))
    .sort((a, b) => rank(a.product) - rank(b.product) || a.index - b.index)
    .map(x => x.product);
}

/** The category of a product as the POS chips see it. */
export function categoryKey(product: ProductDto, categories: ProductCategoryDto[]): string {
  return product.categoryId != null && categories.some(c => c.id === product.categoryId) ? product.categoryId : UNCATEGORIZED;
}

export interface CategoryChip {
  key: string;
  name: string;
}

interface PosUser extends ApplicationUserDto {
  displayName: string;
  initials: string;
}

function initialsOf(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  if (parts.length === 0) {
    return '?';
  }
  const first = parts[0][0];
  const last = parts.length > 1 ? parts[parts.length - 1][0] : '';
  return (first + last).toUpperCase();
}

@Component({
  selector: 'app-pos',
  imports: [FriendlyDatePipe, CurrencyPipe, DatePipe, SkeletonModule, DialogModule, ConfirmDialogModule, ResolveApiUrlPipe, OnboardingCardComponent, TodayStripComponent, YearInReviewBannerComponent],
  template: `
  <div class="pos-page text-surface-900 dark:text-surface-0">
    <!--
      At most one banner above the products, so Wat stays in view on a phone. Each hides itself when it has
      nothing to show or was closed; the next one only shows while the ones before it are hidden. The others
      stay in the page ([hidden]) so they keep their state.
    -->
    <!-- 1. Today's events with your RSVP and polls you haven't answered -->
    <div class="w-full max-w-7xl mx-auto"><app-today-strip #todayStrip /></div>
    <!-- 2. While the Jaaroverzicht is live -->
    <div class="w-full max-w-7xl mx-auto" [hidden]="!!todayStrip.visible()"><app-year-in-review-banner #yearBanner /></div>
    <!-- 3. New members: passkey, push, picture, calendar -->
    <div class="w-full max-w-7xl mx-auto" [hidden]="!!todayStrip.visible() || !!yearBanner.year()"><app-onboarding-card /></div>
    @if (isLoading()) {
      <div class="grid grid-cols-1 lg:grid-cols-12 gap-8" [attr.aria-label]="ls.t().loading" aria-busy="true">
        <div class="lg:col-span-4 grid grid-cols-2 gap-2.5">
          @for (i of skeletonTiles; track i) { <p-skeleton height="4.5rem" borderRadius="1rem" /> }
        </div>
        <div class="lg:col-span-4 grid grid-cols-2 gap-2.5">
          @for (i of skeletonTiles; track i) { <p-skeleton height="3.5rem" borderRadius="1rem" /> }
        </div>
      </div>
    } @else {
      <div class="grid grid-cols-1 lg:grid-cols-12 gap-7 lg:gap-8 w-full max-w-7xl mx-auto">
        <!-- Wat -->
        <section class="lg:col-span-4" aria-labelledby="pos-what">
          <div class="section-head">
            <h2 id="pos-what" class="section-title font-heading">{{ ls.t().what }}</h2>
            @if (selectedProducts().length > 0) {
              <span class="section-meta">{{ ls.translate('selected_count', { count: selectedProducts().length }) }}</span>
            }
          </div>
          @if (categoryChips().length > 1) {
            <div class="chip-bar" role="group" [attr.aria-label]="ls.t().pos_categories">
              <button type="button" class="category-chip"
                [attr.aria-pressed]="activeCategory() === allProducts"
                (click)="selectCategory(allProducts)">{{ ls.t().pos_category_all }}</button>
              @for (chip of categoryChips(); track chip.key) {
                <button type="button" class="category-chip"
                  [attr.aria-pressed]="activeCategory() === chip.key"
                  (click)="selectCategory(chip.key)">
                  {{ chip.name }}
                  @if (selectedCountByCategory().get(chip.key); as count) {
                    <span class="chip-count">{{ count }}</span>
                  }
                </button>
              }
            </div>
          }
          <!-- Two per row, like the app's Kassa -->
          <div class="grid grid-cols-2 gap-2.5">
            @for (product of visibleProducts(); track product.id) {
              <label class="tile product-tile" [class.has-image]="!!product.imageUrl">
                <input type="checkbox" class="sr-only"
                  [checked]="selectedProductIds().has(product.id)"
                  (change)="toggleProduct(product.id)" />
                @if (product.imageUrl) {
                  <img class="product-img" [src]="product.imageUrl | resolveApiUrl" [alt]="product.name"
                    width="48" height="48" loading="lazy" decoding="async" />
                }
                <span class="flex flex-col min-w-0">
                  <span class="font-bold leading-snug line-clamp-2 break-words hyphens-auto" lang="nl">{{ product.name }}</span>
                  <span class="text-[1.0625rem] font-bold tabular-nums text-(--pos-accent-text)">{{ product.price | currency:'EUR':'symbol':'1.2-2' }}</span>
                  @if (stockLabel(product); as stock) {
                    <span class="stock-note">{{ stock }}</span>
                  }
                </span>
                @if (frequentIds().has(product.id)) {
                  <span class="frequent-badge" [attr.title]="ls.t().frequently_ordered">
                    <i class="pi pi-star" aria-hidden="true"></i><span class="sr-only">{{ ls.t().frequently_ordered }}</span>
                  </span>
                }
                <span class="check-badge" aria-hidden="true"><i class="pi pi-check"></i></span>
              </label>
            }
          </div>
        </section>

        <!-- Wie -->
        <section class="lg:col-span-4" aria-labelledby="pos-who">
          <div class="section-head">
            <h2 id="pos-who" class="section-title font-heading">{{ ls.t().who }}</h2>
            @if (selectedUsers().length > 0) {
              <span class="section-meta">{{ ls.translate('people_count', { count: selectedUsers().length }) }}</span>
            }
          </div>
          @if (showUserSearch()) {
            <div class="relative mb-3">
              <i class="pi pi-search absolute left-4 top-1/2 -translate-y-1/2 text-surface-500 dark:text-surface-400" aria-hidden="true"></i>
              <input type="search" enterkeyhint="search" autocomplete="off"
                class="search-input"
                [placeholder]="ls.t().search_people"
                [attr.aria-label]="ls.t().search_people"
                [value]="userQuery()"
                (input)="userQuery.set($any($event.target).value)" />
            </div>
          }
          <div class="grid grid-cols-2 gap-2.5">
            @for (user of visibleUsers(); track user.id) {
              <label class="tile user-tile">
                <input type="checkbox" class="sr-only"
                  [checked]="selectedUserIds().has(user.id)"
                  (change)="toggleUser(user.id)" />
                <span class="avatar" aria-hidden="true">
                  @if (user.profilePictureUrl) {
                    <img [src]="user.profilePictureUrl | resolveApiUrl" alt="" loading="lazy" />
                  } @else {
                    {{ user.initials }}
                  }
                  <span class="avatar-check"><i class="pi pi-check"></i></span>
                </span>
                <span class="text-sm font-medium leading-snug line-clamp-2 min-w-0">{{ user.displayName }}</span>
              </label>
            } @empty {
              <p class="col-span-2 py-6 text-center text-surface-600 dark:text-surface-300">{{ ls.t().no_people_found }}</p>
            }
          </div>
        </section>

        <!--
          Betalen: one element for both layouts. On phones it is a bottom sheet that is always
          within thumb reach; from lg it is a sticky third column.
        -->
        <section #paySection class="pos-pay lg:col-span-4" aria-labelledby="pos-pay">
          <h2 id="pos-pay" class="sr-only lg:not-sr-only section-title font-heading lg:mb-4">{{ ls.t().pay }}</h2>
          <p class="sr-only" aria-live="polite">{{ summaryText() }}</p>

          @if (selectedProductRows().length > 1) {
            <!-- More than one product: an amount per product (2 beers and a cola) -->
            <ul class="list-none m-0 p-0 mb-2 max-h-36 overflow-y-auto" [attr.aria-label]="ls.t().pos_amount_per_product">
              @for (row of selectedProductRows(); track row.id) {
                <li class="flex items-center gap-2 py-0.5">
                  <span class="flex-1 min-w-0 truncate text-sm font-semibold">{{ row.name }}</span>
                  <div class="stepper stepper-sm" role="group" [attr.aria-label]="ls.translate('pos_amount_of', { name: row.name })">
                    <button type="button" class="stepper-btn w-9! h-9!"
                      [attr.aria-label]="ls.translate('pos_decrease_amount_of', { name: row.name })"
                      [disabled]="row.amount <= minAmount"
                      (click)="changeProductAmount(row.id, -1)"><i class="pi pi-minus" aria-hidden="true"></i></button>
                    <span class="w-8 text-center font-bold tabular-nums" aria-live="polite">{{ row.amount }}</span>
                    <button type="button" class="stepper-btn w-9! h-9!"
                      [attr.aria-label]="ls.translate('pos_increase_amount_of', { name: row.name })"
                      [disabled]="row.amount >= maxAmount"
                      (click)="changeProductAmount(row.id, 1)"><i class="pi pi-plus" aria-hidden="true"></i></button>
                  </div>
                </li>
              }
            </ul>
          }

          @if (selectedProductRows().length <= 1 || canSplit()) {
          <div class="flex items-center gap-2.5 mb-3">
            @if (selectedProductRows().length <= 1) {
            <div class="stepper" role="group" [attr.aria-label]="ls.t().amount">
              <button type="button" class="stepper-btn"
                [attr.aria-label]="ls.t().decrease_amount"
                [disabled]="amount() <= minAmount"
                (click)="changeAmount(-1)"><i class="pi pi-minus" aria-hidden="true"></i></button>
              <input type="number" inputmode="numeric" pattern="[0-9]*"
                class="stepper-input"
                [attr.aria-label]="ls.t().amount"
                [min]="minAmount" [max]="maxAmount" step="1"
                [value]="amount()"
                (change)="setAmount($any($event.target).value); $any($event.target).value = amount()" />
              <button type="button" class="stepper-btn"
                [attr.aria-label]="ls.t().increase_amount"
                [disabled]="amount() >= maxAmount"
                (click)="changeAmount(1)"><i class="pi pi-plus" aria-hidden="true"></i></button>
            </div>
            }

            @if (canSplit()) {
              <button type="button" class="split-chip"
                [attr.aria-pressed]="split()"
                (click)="split.set(!split())">
                <i class="pi" [class.pi-check]="split()" [class.pi-users]="!split()" aria-hidden="true"></i>
                {{ ls.t().split_short }}
              </button>
            }
          </div>
          }

          @if (offlineSince(); as since) {
            <p class="offline-note flex items-center gap-2 text-sm font-medium text-(--pos-muted-fg) mb-2.5" role="status">
              <i class="pi pi-wifi" aria-hidden="true"></i>
              {{ ls.translate('pos_offline_since', { time: (since | date:'HH:mm') ?? '' }) }}
            </p>
          }
          @if (queue.items().length > 0) {
            <button type="button" class="queue-chip flex items-center gap-2 w-full min-h-11 px-3.5 py-2 rounded-[.875rem] text-sm font-semibold text-left bg-(--pos-muted-bg) text-(--pos-accent-text) focus-visible:outline-2 focus-visible:outline-(--pos-accent) focus-visible:outline-offset-2 mb-2.5"
              [class.queue-chip-alert]="queue.needsAttention()"
              aria-haspopup="dialog" (click)="openQueue()">
              <i class="pi" [class.pi-spin]="queue.isSending()" [class.pi-spinner]="queue.isSending()" [class.pi-clock]="!queue.isSending()" aria-hidden="true"></i>
              <span class="min-w-0 truncate">{{ queue.summaryText() }}</span>
              <i class="pi pi-chevron-right ml-auto" aria-hidden="true"></i>
            </button>
          }

          <button type="button" class="order-btn"
            [disabled]="!canSubmit()"
            [attr.aria-busy]="isSubmitting()"
            (click)="submitOrder()">
            <span class="flex items-center gap-2.5 text-lg">
              <i class="pi" [class.pi-spin]="isSubmitting()" [class.pi-spinner]="isSubmitting()" [class.pi-shopping-cart]="!isSubmitting()" aria-hidden="true"></i>
              {{ ls.t().order }}
            </span>
            @if (summary(); as s) {
              <span class="flex flex-col items-end leading-tight">
                <span class="text-lg tabular-nums">{{ s.total | currency:'EUR':'symbol':'1.2-2' }}</span>
                @if (selectedUsers().length > 1) {
                  <span class="text-xs font-medium opacity-80 tabular-nums">{{ s.perUser | currency:'EUR':'symbol':'1.2-2' }} {{ ls.t().per_person }}</span>
                }
              </span>
            } @else {
              <span class="text-sm font-medium opacity-80">{{ ls.t().pos_select_hint }}</span>
            }
          </button>
          @if (minimumSaldoError(); as message) {
            <div role="alert" class="minimum-saldo text-sm rounded-xl p-3 flex flex-col gap-2">
              <span>{{ message }}</span>
              <button type="button" class="self-start bg-transparent border-0 p-0 cursor-pointer font-semibold underline" (click)="openTopUpInstructions()">
                {{ ls.t().pos_minimum_saldo_link }} <i class="pi pi-arrow-right text-xs" aria-hidden="true"></i>
              </button>
            </div>
          }

          @if (lastOrder(); as last) {
            <div class="undo-bar mt-2.5" role="status">
              <span class="text-sm font-medium min-w-0 truncate">{{ last.label }}</span>
              <button type="button" class="undo-btn" [disabled]="isUndoing()" [attr.aria-busy]="isUndoing()" (click)="undoLastOrder()">
                <i class="pi" [class.pi-spin]="isUndoing()" [class.pi-spinner]="isUndoing()" [class.pi-undo]="!isUndoing()" aria-hidden="true"></i>
                {{ ls.t().undo }}
              </button>
            </div>
          }

          @if (queuedNotice(); as notice) {
            <div class="undo-bar mt-2.5" role="status">
              <span class="text-sm font-medium min-w-0 truncate"><i class="pi pi-clock mr-1.5" aria-hidden="true"></i>{{ notice }}</span>
            </div>
          }

          @if (isReadOnly()) {
            <p class="mt-2 text-sm text-center text-surface-600 dark:text-surface-300">{{ ls.t().read_only_cannot_order }}</p>
          } @else if (isGuest()) {
            <p class="mt-2 text-sm text-center text-surface-600 dark:text-surface-300">{{ ls.t().guest_cannot_order }}</p>
          }
        </section>
      </div>
    }

    <p-dialog [header]="ls.t().pos_queue_title" [modal]="true" [visible]="queueOpen()" (visibleChange)="queueOpen.set($event)"
      [style]="{ width: '34rem' }" [breakpoints]="{ '640px': '95vw' }" [draggable]="false" [dismissableMask]="true">
      <p class="mt-0 text-sm text-surface-600 dark:text-surface-300">{{ ls.t().pos_queue_explanation }}</p>
      @if (queue.waitingForSignIn()) {
        <p class="text-sm font-medium" role="status">{{ ls.t().pos_queue_signin }}</p>
      }
      <button type="button" class="order-btn queue-send mb-4" [disabled]="queue.isSending() || queue.items().length === 0"
        [attr.aria-busy]="queue.isSending()" (click)="sendQueueNow()">
        <span class="flex items-center gap-2.5">
          <i class="pi" [class.pi-spin]="queue.isSending()" [class.pi-spinner]="queue.isSending()" [class.pi-send]="!queue.isSending()" aria-hidden="true"></i>
          {{ ls.t().pos_queue_send_now }}
        </span>
      </button>
      <ul class="flex flex-col gap-2.5 list-none m-0 p-0">
        @for (item of queueRows(); track item.order.key) {
          <li class="queue-row px-3.5 py-3 rounded-[.875rem] ring-1 ring-(--pos-line)">
            <div class="font-semibold">{{ item.order.description }} · {{ item.order.total | currency:'EUR':'symbol':'1.2-2' }}</div>
            <div class="text-sm text-surface-600 dark:text-surface-300">
              {{ ls.translate('pos_queue_for', { people: item.order.people.join(', '), time: (item.order.createdAt | friendlyDate) }) }}
            </div>
            @if (item.status) {
              <div class="queue-status text-sm font-semibold text-(--pos-alert)">{{ item.status }}</div>
            }
            <div class="flex gap-2 mt-2">
              @if (item.canRetry) {
                <button type="button" class="undo-btn" [disabled]="queue.isSending()" (click)="retryQueued(item.order)">
                  <i class="pi pi-refresh" aria-hidden="true"></i>{{ ls.t().pos_queue_retry }}
                </button>
              }
              <button type="button" class="undo-btn queue-delete" (click)="deleteQueued(item.order)">
                <i class="pi pi-trash" aria-hidden="true"></i>{{ ls.t().delete }}
              </button>
            </div>
          </li>
        } @empty {
          <li class="text-center py-4 text-surface-600 dark:text-surface-300">{{ ls.t().pos_queue_empty }}</li>
        }
      </ul>
    </p-dialog>
    <p-confirmdialog key="pos-queue" />
  </div>
  `,
  styles: [`
    :host {
      display: block;
      --pos-bg: var(--p-surface-0);
      --pos-line: var(--p-surface-200);
      --pos-muted-bg: var(--p-surface-100);
      --pos-muted-fg: var(--p-surface-700);
      --pos-btn-bg: var(--p-surface-0);
      --pos-accent: var(--p-primary-500);
      --pos-accent-text: var(--p-primary-700);
      --pos-selected-bg: var(--p-primary-50);
      --pos-chip-on-bg: var(--p-primary-100);
      --pos-chip-on-fg: var(--p-primary-800);
      --pos-cta-bg: var(--p-primary-700); /* keeps white text above WCAG AA */
      --pos-cta-hover: var(--p-primary-800);
      --pos-cta-fg: #fff;
      --pos-sheet-bg: color-mix(in srgb, var(--p-surface-0) 88%, transparent);
      --pos-pay-bg: var(--p-surface-50);
      --pos-alert: var(--p-red-700);
    }
    :host-context(.dark) {
      --pos-bg: var(--p-surface-900);
      --pos-line: var(--p-surface-800);
      --pos-muted-bg: var(--p-surface-800);
      --pos-muted-fg: var(--p-surface-200);
      --pos-btn-bg: var(--p-surface-700);
      --pos-accent: var(--p-primary-400);
      --pos-accent-text: var(--p-primary-300);
      --pos-selected-bg: color-mix(in srgb, var(--p-primary-500) 14%, var(--p-surface-900));
      --pos-chip-on-bg: color-mix(in srgb, var(--p-primary-500) 20%, var(--p-surface-900));
      --pos-chip-on-fg: var(--p-primary-200);
      --pos-cta-bg: var(--p-primary-400);
      --pos-cta-hover: var(--p-primary-300);
      --pos-cta-fg: var(--p-surface-950);
      --pos-sheet-bg: color-mix(in srgb, var(--p-surface-900) 85%, transparent);
      --pos-pay-bg: var(--p-surface-800);
      --pos-alert: var(--p-red-300);
    }

    .pos-page { padding-bottom: calc(10rem + env(safe-area-inset-bottom)); }

    .section-head { display: flex; align-items: baseline; justify-content: space-between; margin-bottom: .75rem; }
    .section-title { font-size: 1.25rem; font-weight: 700; letter-spacing: -.01em; }
    .section-meta { font-size: .875rem; font-weight: 500; color: var(--pos-accent-text); }

    /* Selectable tiles: a visually hidden native checkbox inside a label */
    .tile {
      position: relative; cursor: pointer; user-select: none; -webkit-tap-highlight-color: transparent;
      border-radius: 1rem; background: var(--pos-bg); box-shadow: 0 0 0 1px var(--pos-line);
      transition: box-shadow .15s, background-color .15s, transform .1s;
    }
    .tile:active { transform: scale(.97); }
    .tile:has(:checked) { background: var(--pos-selected-bg); box-shadow: 0 0 0 2px var(--pos-accent); }
    .tile:has(:focus-visible) { outline: 2px solid var(--pos-accent); outline-offset: 3px; }

    /* Like the app's Kassa tiles: picture on the left, bold name, green price, star bottom right */
    .product-tile {
      display: flex; align-items: center; gap: .625rem;
      min-height: 4.5rem; padding: .75rem 1.75rem .75rem .75rem;
    }
    /* Fixed size, so the tiles don't jump while pictures load */
    .product-img {
      width: 2.75rem; height: 2.75rem; flex: none; border-radius: .625rem; object-fit: cover;
      background: var(--pos-muted-bg);
    }

    /* Category chips: one scrollable row, so the tiles below never move when it wraps */
    .chip-bar {
      display: flex; gap: .5rem; overflow-x: auto; margin: 0 -.25rem .75rem; padding: .25rem;
      scrollbar-width: none; -webkit-overflow-scrolling: touch;
    }
    .chip-bar::-webkit-scrollbar { display: none; }
    .category-chip {
      display: inline-flex; align-items: center; gap: .375rem; flex: none;
      min-height: 2.75rem; padding: 0 1rem; border-radius: 9999px; font-weight: 600; white-space: nowrap;
      background: var(--pos-muted-bg); color: inherit; transition: background-color .15s, color .15s;
    }
    .category-chip[aria-pressed='true'] {
      background: var(--pos-chip-on-bg); color: var(--pos-chip-on-fg); box-shadow: inset 0 0 0 2px var(--pos-accent);
    }
    .category-chip:focus-visible { outline: 2px solid var(--pos-accent); outline-offset: 2px; }
    .chip-count {
      display: grid; place-items: center; min-width: 1.375rem; height: 1.375rem; padding: 0 .375rem;
      border-radius: 9999px; font-size: .75rem; font-variant-numeric: tabular-nums;
      background: var(--p-primary-500); color: #fff;
    }
    .minimum-saldo { border: 1px solid; color: var(--pos-alert); }
    .frequent-badge { position: absolute; right: .75rem; bottom: .625rem; line-height: 1; color: var(--pos-accent-text); }
    .frequent-badge .pi { font-size: .75rem; }
    .stock-note { font-size: .8125rem; font-weight: 600; line-height: 1.2; color: var(--pos-alert); }
    .undo-bar {
      display: flex; align-items: center; justify-content: space-between; gap: .75rem;
      padding: .5rem .5rem .5rem .875rem; border-radius: .875rem;
      background: var(--pos-muted-bg); color: var(--pos-muted-fg);
    }
    .undo-btn {
      display: inline-flex; align-items: center; gap: .375rem; flex-shrink: 0;
      min-height: 2.5rem; padding: 0 .875rem; border-radius: .625rem;
      font-weight: 600; color: var(--pos-accent-text); background: var(--pos-btn-bg);
    }
    .undo-btn:focus-visible { outline: 2px solid var(--pos-accent); outline-offset: 2px; }
    .undo-btn:disabled { opacity: .6; }
    .queue-send { justify-content: center; }
    .queue-chip-alert, .queue-delete { color: var(--pos-alert); }
    .user-tile { display: flex; align-items: center; gap: .625rem; min-height: 3.5rem; padding: .5rem .75rem .5rem .5rem; }

    .check-badge, .avatar-check {
      display: grid; place-items: center; border-radius: 9999px;
      background: var(--p-primary-500); color: #fff;
      opacity: 0; transform: scale(.5); transition: opacity .15s, transform .15s;
    }
    .tile:has(:checked) :is(.check-badge, .avatar-check) { opacity: 1; transform: none; }
    /* PrimeUI gives every .pi a fixed size, so size the icons themselves */
    .check-badge { position: absolute; top: .5rem; right: .5rem; width: 1.375rem; height: 1.375rem; }
    .check-badge .pi { font-size: .625rem; font-weight: 700; }
    .avatar-check { position: absolute; inset: 0; }
    .avatar-check .pi { font-size: .875rem; }

    .avatar {
      position: relative; flex: none; display: grid; place-items: center;
      width: 2.5rem; height: 2.5rem; border-radius: 9999px; overflow: hidden;
      font-size: .8125rem; font-weight: 700; letter-spacing: .02em;
      background: var(--pos-muted-bg); color: var(--pos-muted-fg);
    }
    .avatar img { width: 100%; height: 100%; object-fit: cover; }

    .search-input {
      width: 100%; min-height: 3rem; padding: 0 1rem 0 2.75rem; border: none; border-radius: 9999px;
      background: var(--pos-bg); color: inherit; box-shadow: 0 0 0 1px var(--pos-line); outline: none;
    }
    .search-input:focus-visible { box-shadow: 0 0 0 2px var(--pos-accent); }
    .search-input::placeholder { color: var(--p-surface-500); }

    /* Amount stepper: one pill */
    .stepper { display: inline-flex; align-items: center; padding: .25rem; border-radius: 9999px; background: var(--pos-muted-bg); }
    .stepper-btn {
      display: grid; place-items: center; width: 2.75rem; height: 2.75rem; border-radius: 9999px;
      background: var(--pos-btn-bg); color: inherit; box-shadow: 0 1px 2px rgba(0, 0, 0, .08);
      transition: transform .1s, opacity .15s;
    }
    .stepper-btn:disabled { opacity: .4; box-shadow: none; }
    .stepper-input {
      width: 2.75rem; border: none; background: transparent; color: inherit; text-align: center;
      font-size: 1.125rem; font-weight: 700; font-variant-numeric: tabular-nums; -moz-appearance: textfield;
    }
    .stepper-input::-webkit-inner-spin-button, .stepper-input::-webkit-outer-spin-button { -webkit-appearance: none; margin: 0; }

    .split-chip {
      display: inline-flex; align-items: center; gap: .5rem; height: 3.25rem; padding: 0 1.125rem;
      border-radius: 9999px; font-weight: 600; background: var(--pos-muted-bg); color: inherit;
      transition: background-color .15s, color .15s;
    }
    .split-chip[aria-pressed='true'] {
      background: var(--pos-chip-on-bg); color: var(--pos-chip-on-fg); box-shadow: inset 0 0 0 2px var(--pos-accent);
    }

    .order-btn {
      display: flex; align-items: center; justify-content: space-between; gap: 1rem;
      width: 100%; min-height: 3.5rem; padding: .5rem 1.25rem; border-radius: 1.125rem; font-weight: 700;
      background: var(--pos-cta-bg); color: var(--pos-cta-fg);
      box-shadow: 0 6px 20px -6px color-mix(in srgb, var(--p-primary-600) 60%, transparent);
      transition: transform .1s, background-color .15s, opacity .15s;
    }
    .order-btn:hover:not(:disabled) { background: var(--pos-cta-hover); }
    .order-btn:disabled { cursor: not-allowed; box-shadow: none; opacity: .55; }

    .stepper-btn:active:not(:disabled), .order-btn:active:not(:disabled) { transform: scale(.95); }
    :is(.stepper-btn, .split-chip, .order-btn):focus-visible { outline: 2px solid var(--pos-accent); outline-offset: 2px; }
    .stepper-input:focus-visible { outline: 2px solid var(--pos-accent); border-radius: .5rem; }

    /* Phones and tablets: the pay section is a frosted bottom sheet */
    @media (max-width: 1023.98px) {
      .pos-pay {
        /* Above the website's bottom tab bar on phones (--tab-bar-height is 0 without it) */
        position: fixed; inset-inline: 0; bottom: var(--tab-bar-height, 0px); z-index: 100;
        padding: 1rem 1rem calc(1rem + var(--tab-bar-safe-bottom, env(safe-area-inset-bottom)));
        border-radius: 1.5rem 1.5rem 0 0; background: var(--pos-sheet-bg);
        -webkit-backdrop-filter: saturate(1.6) blur(18px); backdrop-filter: saturate(1.6) blur(18px);
        box-shadow: 0 -1px 0 var(--pos-line), 0 -12px 32px -12px rgba(0, 0, 0, .25);
      }
    }

    /* Desktop: no bottom sheet, pay column sticks while scrolling the people list */
    @media (min-width: 1024px) {
      .pos-page { padding-bottom: 0; }
      .pos-pay { position: sticky; top: 0; align-self: start; padding: 1.25rem; border-radius: 1.25rem; background: var(--pos-pay-bg); }
      .pos-pay .stepper, .pos-pay .split-chip:not([aria-pressed='true']) { background: var(--pos-bg); }
      .pos-pay .order-btn { min-height: 3.75rem; }
    }

    @media (prefers-reduced-motion: reduce) {
      *, .tile:active, .stepper-btn:active, .order-btn:active { transition: none !important; transform: none !important; }
    }
  `],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(document:pointerdown)': 'noteActivity()',
    '(document:keydown)': 'noteActivity()',
    '(document:wheel)': 'noteActivity()',
    '(window:online)': 'onOnline()',
  },
})
export default class PosComponent implements OnInit, OnDestroy {
  private readonly orderService = inject(OrderService);
  private readonly messageService = inject(MessageService);
  private readonly authService = inject(AuthService);
  private readonly popupService = inject(AchievementPopupService);
  private readonly currency = new CurrencyPipe(inject(LOCALE_ID));
  readonly ls = inject(LanguageService);

  private readonly document = inject(DOCUMENT);
  private readonly router = inject(Router);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly embedded = inject(EmbeddedService);
  private readonly wakeLock = inject(WakeLockService);
  private readonly paySection = viewChild<ElementRef<HTMLElement>>('paySection');
  private readonly confirmationService = inject(ConfirmationService);
  readonly queue = inject(OfflineOrderQueueService);

  /** Set while the POS shows the data it loaded last, because the API can't be reached: when that was loaded. */
  readonly offlineSince = signal<string | null>(null);
  /** "In de wachtrij: 2× Bier", for a few seconds after an order went into the queue. */
  readonly queuedNotice = signal<string | null>(null);
  private queuedTimer: ReturnType<typeof setTimeout> | undefined;
  readonly queueOpen = signal(false);

  /** The queue sheet's rows: waiting, too old (sent by hand only) or refused (with the API's message). */
  readonly queueRows = computed(() => {
    const now = this.queue.now();
    return this.queue.items().map(order => {
      const stale = isStale(order, now);
      const failed = isFailed(order);
      const status = failed ? `${this.ls.t().pos_queue_failed_section}: ${order.failure}` : stale ? this.ls.t().pos_queue_stale : null;
      return { order, status, canRetry: failed || stale };
    });
  });

  readonly minAmount = MIN_AMOUNT;
  readonly maxAmount = MAX_AMOUNT;
  readonly skeletonTiles = [1, 2, 3, 4, 5, 6];

  readonly isLoading = signal(true);
  readonly isSubmitting = signal(false);
  /**
   * The Idempotency-Key of an order that may or may not have arrived (no answer, or a server error). Sending the
   * same order again reuses it, so the API charges once; any other order gets a new key.
   */
  private pendingRequest: { fingerprint: string; key: string } | null = null;
  readonly isUndoing = signal(false);

  /** The order that was just placed, while it can still be undone from here. */
  readonly lastOrder = signal<{ orderIds: string[]; label: string } | null>(null);
  private undoTimer: ReturnType<typeof setTimeout> | undefined;

  readonly products = signal<ProductDto[]>([]);
  readonly categories = signal<ProductCategoryDto[]>([]);
  readonly allProducts = ALL_PRODUCTS;
  /** The category chip that is on; "all" shows every product. */
  private readonly selectedCategory = signal<string>(ALL_PRODUCTS);
  /** The signed-in user's most ordered products; they come first and get a star. */
  readonly frequentIds = signal<ReadonlySet<string>>(new Set());
  readonly users = signal<ApplicationUserDto[]>([]);

  readonly selectedProducts = signal<string[]>([]);
  readonly selectedUsers = signal<string[]>([]);
  readonly amount = signal(MIN_AMOUNT);
  /** Amounts that differ per product, set on the per-product steppers; the others use amount(). */
  readonly productAmounts = signal<ReadonlyMap<string, number>>(new Map());
  readonly split = signal(false);
  readonly userQuery = signal('');

  private readonly currentUser = computed(() => this.authService.currentUser());
  /** The last order was refused for the minimum saldo: shown under the order button until the next order. */
  readonly minimumSaldoError = signal<string | null>(null);

  openTopUpInstructions(): void {
    void this.router.navigate(['/orders/saldo'], { queryParams: { opwaarderen: 1 } });
  }

  /** "Nog 3" when the stock is tracked and low, "Op" when it ran out (stale or offline data); null otherwise. */
  stockLabel(product: ProductDto): string | null {
    if (product.trackStock === false) {
      return null;
    }
    if (product.stock <= 0) {
      return this.ls.t().pos_out_of_stock;
    }
    return product.isLowStock ? this.ls.translate('pos_stock_left', { count: product.stock }) : null;
  }

  readonly isGuest = computed(() => this.currentUser()?.roles?.includes('Guest') ?? false);
  /** A review account (Reviewer role only): the API refuses its orders. */
  readonly isReadOnly = computed(() => this.currentUser()?.readOnly === true);
  /**
   * A shared kiosk account on a tablet at the bar: the POS clears itself for the next person and shows the
   * live display when nobody uses it. Not inside the mobile app, which has its own POS.
   */
  readonly isKiosk = computed(() => (this.currentUser()?.roles?.includes('Kiosk') ?? false) && !this.embedded.isEmbedded);
  private kioskResetTimer: ReturnType<typeof setTimeout> | undefined;
  private kioskScreensaverTimer: ReturnType<typeof setTimeout> | undefined;

  readonly selectedProductIds = computed(() => new Set(this.selectedProducts()));

  /** The selected products in the order they were picked, each with its amount. */
  readonly selectedProductRows = computed(() => {
    const byId = new Map(this.products().map(p => [p.id, p]));
    const overrides = this.productAmounts();
    const amount = this.amount();
    return this.selectedProducts()
      .map(id => byId.get(id))
      .filter((p): p is ProductDto => !!p)
      .map(p => ({ id: p.id, name: p.name, price: p.price, amount: overrides.get(p.id) ?? amount }));
  });

  /** The categories that have products, in the admin's order, and "Overig" for products without one. */
  readonly categoryChips = computed<CategoryChip[]>(() => {
    const categories = this.categories();
    const used = new Set(this.products().map(p => categoryKey(p, categories)));
    const chips: CategoryChip[] = categories.filter(c => used.has(c.id)).map(c => ({ key: c.id, name: c.name }));
    if (chips.length > 0 && used.has(UNCATEGORIZED)) {
      chips.push({ key: UNCATEGORIZED, name: this.ls.t().pos_category_other });
    }
    return chips;
  });

  /** The chip that is on; back to "all" when its category no longer has products. */
  readonly activeCategory = computed(() => {
    const selected = this.selectedCategory();
    return this.categoryChips().length > 1 && this.categoryChips().some(c => c.key === selected) ? selected : ALL_PRODUCTS;
  });

  /** The products of the active chip, in the order of products() (frequent first). */
  readonly visibleProducts = computed(() => {
    const active = this.activeCategory();
    if (active === ALL_PRODUCTS) {
      return this.products();
    }
    const categories = this.categories();
    return this.products().filter(p => categoryKey(p, categories) === active);
  });

  /** How many selected products each chip holds, so a selection in another category stays visible. */
  readonly selectedCountByCategory = computed(() => {
    const categories = this.categories();
    const selected = this.selectedProductIds();
    const counts = new Map<string, number>();
    for (const product of this.products()) {
      if (selected.has(product.id)) {
        const key = categoryKey(product, categories);
        counts.set(key, (counts.get(key) ?? 0) + 1);
      }
    }
    return counts;
  });
  readonly selectedUserIds = computed(() => new Set(this.selectedUsers()));

  /** The logged-in user comes first: on a phone you mostly order for yourself. */
  private readonly sortedUsers = computed<PosUser[]>(() => {
    const me = this.currentUser()?.id;
    const users = this.users().map(u => {
      const displayName = u.fullName || u.userName;
      return { ...u, displayName, initials: initialsOf(displayName) };
    });
    const self = users.filter(u => u.id === me);
    return self.length ? [...self, ...users.filter(u => u.id !== me)] : users;
  });

  readonly showUserSearch = computed(() => this.users().length > USER_SEARCH_THRESHOLD);

  readonly visibleUsers = computed(() => {
    const query = this.userQuery().trim().toLowerCase();
    if (!query) {
      return this.sortedUsers();
    }
    return this.sortedUsers().filter(u =>
      u.displayName.toLowerCase().includes(query) || (u.userName ?? '').toLowerCase().includes(query));
  });

  readonly canSplit = computed(() => this.selectedUsers().length > 1);

  /**
   * Cost preview, mirroring CreateOrderHandler: with split each person pays every product's
   * price divided by the number of people, rounded up to the cent, times the amount.
   */
  readonly summary = computed(() => {
    const userCount = this.selectedUsers().length;
    const ids = this.selectedProductIds();
    if (ids.size === 0 || userCount === 0) {
      return null;
    }
    const split = this.split() && userCount > 1;
    const perUserCents = this.selectedProductRows()
      .reduce((sum, p) => {
        const cents = Math.round(p.price * 100);
        return sum + (split ? Math.ceil(cents / userCount) : cents) * p.amount;
      }, 0);
    return { perUser: perUserCents / 100, total: (perUserCents * userCount) / 100 };
  });

  /** Announced to screen readers whenever the price changes. */
  readonly summaryText = computed(() => {
    const s = this.summary();
    if (!s) {
      return this.ls.t().pos_select_hint;
    }
    const fmt = (v: number) => this.currency.transform(v, 'EUR', 'symbol', '1.2-2') ?? '';
    return this.selectedUsers().length > 1
      ? `${this.ls.t().total} ${fmt(s.total)}, ${fmt(s.perUser)} ${this.ls.t().per_person}`
      : `${this.ls.t().total} ${fmt(s.total)}`;
  });

  readonly canSubmit = computed(() =>
    !this.isSubmitting() && !this.isGuest() && !this.isReadOnly() && this.summary() !== null);

  constructor() {
    // On phones the pay section is a fixed bottom sheet. Publish its height so the global
    // toast (styles.css, --app-bottom-offset) is shown above it instead of behind it.
    effect(onCleanup => {
      const el = this.paySection()?.nativeElement;
      if (!el || typeof ResizeObserver === 'undefined') {
        return;
      }
      const root = this.document.documentElement;
      const update = () => {
        const isSheet = getComputedStyle(el).position === 'fixed';
        root.style.setProperty('--app-bottom-offset', isSheet ? `${el.offsetHeight}px` : '0px');
      };
      const observer = new ResizeObserver(update);
      observer.observe(el);
      update();
      onCleanup(() => {
        observer.disconnect();
        root.style.removeProperty('--app-bottom-offset');
      });
    });

    // Kiosk: keep the screen on and start the idle timers (the current user can arrive after the page).
    effect(onCleanup => {
      if (!this.isKiosk()) {
        return;
      }
      const release = this.wakeLock.acquire();
      untracked(() => this.noteActivity());
      onCleanup(() => {
        release();
        this.stopKioskTimers();
      });
    });
  }

  /** Any touch, key or scroll at a kiosk restarts the idle timers. */
  noteActivity() {
    if (!this.isKiosk()) {
      return;
    }
    this.stopKioskTimers();
    this.kioskResetTimer = setTimeout(() => this.resetForNextPerson(), KIOSK_RESET_MS);
    this.kioskScreensaverTimer = setTimeout(() => this.showScreensaver(), KIOSK_SCREENSAVER_MS);
  }

  /** Clears whatever the previous person left selected, so nobody orders on their behalf by accident. */
  private resetForNextPerson() {
    if (this.isSubmitting()) {
      this.kioskResetTimer = setTimeout(() => this.resetForNextPerson(), KIOSK_RESET_MS);
      return;
    }
    this.pendingRequest = null;
    this.clearUndo();
    this.queueOpen.set(false);
    this.queuedNotice.set(null);
    this.selectedProducts.set([]);
    this.productAmounts.set(new Map());
    this.resetSelection();
    this.amount.set(MIN_AMOUNT);
    this.split.set(false);
    this.userQuery.set('');
    this.selectedCategory.set(ALL_PRODUCTS);
    (this.document.activeElement as HTMLElement | null)?.blur?.();
    // The main layout scrolls its content area, not the window.
    const scroller = this.host.nativeElement.closest<HTMLElement>('.content-area');
    if (scroller) {
      scroller.scrollTop = 0;
    }
  }

  /** Shows the live display; a tap there brings the POS back. */
  private showScreensaver() {
    if (this.isSubmitting()) {
      this.kioskScreensaverTimer = setTimeout(() => this.showScreensaver(), KIOSK_RESET_MS);
      return;
    }
    void this.router.navigate(['/leaderboard/livedisplay'], { queryParams: { kiosk: 1 } });
  }

  private stopKioskTimers() {
    clearTimeout(this.kioskResetTimer);
    clearTimeout(this.kioskScreensaverTimer);
  }

  ngOnInit() {
    this.loadData();
  }

  /** Loads products and people; without a connection the POS works on the data it loaded last. */
  private loadData() {
    this.orderService.initialize().subscribe({
      next: (data) => {
        this.applyData(data);
        this.offlineSince.set(null);
        this.queue.saveSnapshot(data);
      },
      error: (err) => {
        const snapshot = isConnectionError(err) ? this.queue.loadSnapshot() : null;
        if (snapshot) {
          if (this.isLoading()) {
            this.applyData(snapshot.data);
          }
          this.offlineSince.set(snapshot.savedAt);
        } else {
          this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().load_failed });
          this.isLoading.set(false);
        }
        console.error(err);
      }
    });
  }

  private applyData(data: OrderInitializeDto) {
    const frequent = data.frequentProductIds ?? [];
    const categories = [...(data.categories ?? [])].sort((a, b) => a.sortOrder - b.sortOrder);
    this.frequentIds.set(new Set(frequent));
    this.categories.set(categories);
    this.products.set(frequentFirst(orderByCategory(data.products ?? [], categories), frequent));
    this.users.set(data.users || []);
    this.resetSelection();
    this.isLoading.set(false);
  }

  /** The browser is back online: fresh data instead of the last loaded. */
  onOnline() {
    if (this.offlineSince()) {
      this.loadData();
    }
  }

  selectCategory(key: string) {
    this.selectedCategory.set(key);
  }

  toggleProduct(id: string) {
    const removing = this.selectedProducts().includes(id);
    if (removing && this.selectedProducts().length === 2) {
      // Back to one product: the single stepper takes over the amount of the one that stays.
      const remaining = this.selectedProductRows().find(r => r.id !== id);
      if (remaining) {
        this.amount.set(remaining.amount);
      }
      this.productAmounts.set(new Map());
    } else if (removing) {
      this.productAmounts.update(map => {
        const next = new Map(map);
        next.delete(id);
        return next;
      });
    }
    this.selectedProducts.update(ids => removing ? ids.filter(x => x !== id) : [...ids, id]);
  }

  /** Changes the amount of one product when more than one is selected. */
  changeProductAmount(id: string, delta: number) {
    const current = this.productAmounts().get(id) ?? this.amount();
    const next = Math.min(MAX_AMOUNT, Math.max(MIN_AMOUNT, current + delta));
    this.productAmounts.update(map => new Map(map).set(id, next));
  }

  toggleUser(id: string) {
    this.selectedUsers.update(ids => ids.includes(id) ? ids.filter(x => x !== id) : [...ids, id]);
    if (this.selectedUsers().length < 2) {
      this.split.set(false);
    }
  }

  changeAmount(delta: number) {
    this.setAmount(this.amount() + delta);
  }

  /** Accepts free input (e.g. "2.5", "", "300") and clamps it to a whole number in range. */
  setAmount(value: number | string) {
    const parsed = Math.trunc(Number(value));
    this.amount.set(Number.isFinite(parsed) ? Math.min(MAX_AMOUNT, Math.max(MIN_AMOUNT, parsed)) : MIN_AMOUNT);
  }

  submitOrder() {
    if (!this.canSubmit()) {
      return;
    }

    this.isSubmitting.set(true);
    this.minimumSaldoError.set(null);

    const rows = this.selectedProductRows();
    const sameAmount = rows.every(r => r.amount === rows[0]?.amount);
    const order: OrderSubmitDto = {
      products: this.selectedProducts(),
      users: this.selectedUsers(),
      amount: sameAmount && rows.length > 0 ? rows[0].amount : this.amount(),
      split: this.split() && this.selectedUsers().length > 1
    };
    // Only when the amounts differ, so the request stays the same as before for older APIs and queued orders.
    if (!sameAmount) {
      order.productAmounts = Object.fromEntries(rows.map(r => [r.id, r.amount]));
    }
    const fingerprint = JSON.stringify([[...order.products].sort((a, b) => a.localeCompare(b)), [...order.users].sort((a, b) => a.localeCompare(b)), order.amount, order.split, rows.map(r => `${r.id}:${r.amount}`).sort((a, b) => a.localeCompare(b))]);
    if (this.pendingRequest?.fingerprint !== fingerprint) {
      this.pendingRequest = { fingerprint, key: newRequestId() };
    }

    const queued: QueuedOrder = {
      key: this.pendingRequest.key,
      order,
      description: this.orderDescription(),
      people: this.sortedUsers().filter(u => order.users.includes(u.id)).map(u => u.displayName),
      total: this.summary()?.total ?? 0,
      createdAt: new Date().toISOString(),
    };

    // Offline, or orders still waiting (they go first, in order): straight into the queue.
    const offline = this.document.defaultView?.navigator?.onLine === false;
    const waiting = this.queue.items().some(o => isPending(o, Date.now()));
    if (this.queue.enabled && (offline || waiting) && this.queueOrder(queued)) {
      void this.queue.flush();
      return;
    }

    const request = this.orderService.submit(order, this.pendingRequest.key);
    (this.queue.enabled ? request.pipe(timeout(SEND_TIMEOUT_MS)) : request).subscribe({
      next: (placed) => {
        this.pendingRequest = null;
        this.messageService.add({ severity: 'success', summary: this.ls.t().success, detail: this.ls.t().order_placed });
        this.offerUndo(placed, this.orderLabel());
        this.authService.refreshCurrentUser();
        this.isSubmitting.set(false);

        // Check for newly acquired achievements after placing order
        this.popupService.checkUnseenAchievements();

        this.clearForm();
      },
      error: (err: unknown) => {
        // No answer: it may or may not have arrived. The queue sends it again with the same key.
        if (this.queue.enabled && isConnectionError(err) && this.queueOrder(queued)) {
          return;
        }
        const status = err instanceof HttpErrorResponse ? err.status : 0;
        // Only a lost or failed answer may have been placed after all; a refusal (4xx) wasn't.
        if (status > 0 && status < 500) {
          this.pendingRequest = null;
        }
        const detail = err instanceof HttpErrorResponse && status === 409 && typeof err.error?.detail === 'string'
          ? err.error.detail : this.ls.t().order_failed;
        if (err instanceof HttpErrorResponse && status === 409 && err.error?.code === 'minimum_saldo') {
          // Stays under the order button, with the way to Mijn saldo's top-up instructions.
          this.minimumSaldoError.set(detail);
        } else {
          this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail });
        }
        this.isSubmitting.set(false);
        console.error(err);
      }
    });
  }

  /** Empties the form for the next order. */
  private clearForm() {
    this.selectedProducts.set([]);
    this.productAmounts.set(new Map());
    this.resetSelection();
    this.amount.set(MIN_AMOUNT);
    this.split.set(false);
    this.userQuery.set('');
  }

  /** Puts the order in the queue and clears the form as after a normal order. False when it can't be kept. */
  private queueOrder(queued: QueuedOrder): boolean {
    if (!this.queue.enqueue(queued)) {
      return false;
    }
    this.pendingRequest = null;
    this.isSubmitting.set(false);
    this.clearUndo();
    this.messageService.add({ severity: 'info', summary: this.ls.t().pos_queue_title, detail: this.ls.t().order_queued });
    clearTimeout(this.queuedTimer);
    this.queuedNotice.set(this.ls.translate('order_queued_short', { what: queued.description }));
    this.queuedTimer = setTimeout(() => this.queuedNotice.set(null), QUEUED_VISIBLE_MS);
    this.clearForm();
    return true;
  }

  openQueue() {
    this.noteActivity();
    this.queue.now.set(Date.now());
    this.queueOpen.set(true);
  }

  async sendQueueNow() {
    this.noteActivity();
    const sent = await this.queue.flush(true);
    if (sent === 0 && this.queue.waitingForSignIn()) {
      this.messageService.add({ severity: 'warn', summary: this.ls.t().pos_queue_title, detail: this.ls.t().pos_queue_signin });
    } else if (sent === 0 && this.queue.pendingCount() > 0) {
      this.messageService.add({ severity: 'warn', summary: this.ls.t().pos_queue_title, detail: this.ls.t().pos_queue_still_offline });
    }
  }

  /** Sends a refused or too old order again, by hand (a too old one after a warning). */
  retryQueued(order: QueuedOrder) {
    this.noteActivity();
    const send = async () => {
      const result = await this.queue.retry(order.key);
      if (result === 'sent') {
        this.messageService.add({ severity: 'success', summary: this.ls.t().success, detail: this.queue.sentText(1) });
      } else if (result === 'refused') {
        const failure = this.queue.items().find(o => o.key === order.key)?.failure ?? this.ls.t().order_failed;
        this.messageService.add({ severity: 'error', summary: this.ls.t().order_failed, detail: failure });
      } else if (result === 'signin') {
        this.messageService.add({ severity: 'warn', summary: this.ls.t().pos_queue_title, detail: this.ls.t().pos_queue_signin });
      } else if (result === 'retry') {
        this.messageService.add({ severity: 'warn', summary: this.ls.t().pos_queue_title, detail: this.ls.t().pos_queue_still_offline });
      }
    };
    if (!isStale(order, Date.now())) {
      void send();
      return;
    }
    this.confirmationService.confirm({
      key: 'pos-queue',
      header: this.ls.t().pos_queue_stale,
      message: this.ls.t().pos_queue_stale_hint,
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: this.ls.t().pos_queue_retry,
      rejectLabel: this.ls.t().cancel,
      accept: () => void send(),
    });
  }

  /** Removes a queued order without sending it, after a confirmation. */
  deleteQueued(order: QueuedOrder) {
    this.noteActivity();
    this.confirmationService.confirm({
      key: 'pos-queue',
      header: this.ls.t().pos_queue_delete_title,
      message: this.ls.translate('pos_queue_delete_confirm', { order: order.description }),
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: this.ls.t().delete,
      rejectLabel: this.ls.t().cancel,
      acceptButtonStyleClass: 'p-button-danger',
      accept: () => this.queue.remove(order.key),
    });
  }

  ngOnDestroy() {
    clearTimeout(this.undoTimer);
    clearTimeout(this.queuedTimer);
    this.stopKioskTimers();
  }

  undoLastOrder() {
    const last = this.lastOrder();
    if (!last || this.isUndoing()) {
      return;
    }
    this.isUndoing.set(true);
    this.orderService.undo(last.orderIds).subscribe({
      next: () => {
        this.clearUndo();
        this.isUndoing.set(false);
        this.messageService.add({ severity: 'success', summary: this.ls.t().success, detail: this.ls.t().order_undone });
        this.authService.refreshCurrentUser();
      },
      error: (err) => {
        this.clearUndo();
        this.isUndoing.set(false);
        this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().undo_failed });
        console.error(err);
      }
    });
  }

  /** "2× Bier voor Jan" style summary of the current selection, shown next to the undo button. */
  private orderLabel(): string {
    return this.ls.translate('order_placed_short', { what: this.orderDescription() });
  }

  /** "2× Bier, Fris" for the current selection. */
  private orderDescription(): string {
    const rows = this.selectedProductRows();
    if (rows.some(r => r.amount !== rows[0].amount)) {
      // "2× Bier, Cola" when the amounts differ.
      return rows.map(r => r.amount > 1 ? `${r.amount}× ${r.name}` : r.name).join(', ');
    }
    const names = rows.map(r => r.name).join(', ');
    const amount = rows[0]?.amount ?? this.amount();
    return amount > 1 ? `${amount}× ${names}` : names;
  }

  /** Shows the undo button until a few seconds before the server stops accepting the undo. */
  private offerUndo(placed: OrderPlacedDto | null, label: string) {
    this.clearUndo();
    if (!placed?.orderIds?.length) {
      return;
    }
    const serverLeft = Date.parse(placed.undoUntil) - Date.now() - UNDO_SAFETY_MS;
    const visibleFor = Math.min(UNDO_VISIBLE_MS, Number.isFinite(serverLeft) ? serverLeft : UNDO_VISIBLE_MS);
    if (visibleFor <= 0) {
      return;
    }
    this.lastOrder.set({ orderIds: placed.orderIds, label });
    this.undoTimer = setTimeout(() => this.lastOrder.set(null), visibleFor);
  }

  private clearUndo() {
    clearTimeout(this.undoTimer);
    this.lastOrder.set(null);
  }

  /** Preselect yourself (not on a shared kiosk account). */
  private resetSelection() {
    const user = this.currentUser();
    const isKiosk = user?.roles?.includes('Kiosk') ?? false;
    if (user?.id && !isKiosk && this.users().some(u => u.id === user.id)) {
      this.selectedUsers.set([user.id]);
    } else {
      this.selectedUsers.set([]);
    }
  }
}
