import {
  ChangeDetectionStrategy,
  Component,
  DOCUMENT,
  ElementRef,
  computed,
  effect,
  inject,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { ButtonModule } from '@openng/optimus-ui/button';
import { DialogModule } from '@openng/optimus-ui/dialog';
import { IconFieldModule } from '@openng/optimus-ui/iconfield';
import { InputIconModule } from '@openng/optimus-ui/inputicon';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { Subject, catchError, debounceTime, distinctUntilChanged, of, switchMap } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { SearchResultsDto } from '../../core/models/search.model';
import { LanguageService } from '../../core/services/language.service';
import { UserProfileDrawerService } from '../../core/services/user-profile-drawer.service';
import { ResolveApiUrlPipe } from '../../shared/pipes/resolve-api-url.pipe';
import { buildMenuItems, probeQuotesAccess } from '../sidebar/menu-items';
import { YearInReviewService } from '../../features/year-in-review/services/year-in-review.service';
import { MIN_SEARCH_LENGTH, SiteSearchService } from './site-search.service';
import {
  SearchResultItem,
  SearchResultKind,
  buildSearchGroups,
  flattenMenu,
  matchPages,
} from './site-search';

/** Wait this long after the last keystroke before asking the API. */
export const SEARCH_DEBOUNCE_MS = 250;

/** Failed searches resolve to this, so the dialog can tell "nothing found" from "something broke". */
const FAILED = 'failed' as const;

/**
 * The header's search button and dialog (also Ctrl/Cmd+K): members, events, quotes and products
 * from the API, plus the menu's pages matched here.
 */
@Component({
  selector: 'app-site-search',
  imports: [
    ButtonModule,
    DialogModule,
    IconFieldModule,
    InputIconModule,
    InputTextModule,
    DatePipe,
    CurrencyPipe,
    ResolveApiUrlPipe,
  ],
  host: { '(document:keydown)': 'onDocumentKeydown($event)' },
  template: `
    <p-button
      icon="pi pi-search"
      [text]="true"
      [rounded]="true"
      severity="secondary"
      [ariaLabel]="t().site_search_open"
      [attr.title]="t().site_search_open"
      aria-haspopup="dialog"
      (onClick)="open()"
      styleClass="text-surface-600 dark:text-surface-400 hover:bg-surface-100 dark:hover:bg-surface-800"
    />

    <p-dialog
      [(visible)]="visible"
      [modal]="true"
      [dismissableMask]="true"
      [closeOnEscape]="true"
      [draggable]="false"
      [resizable]="false"
      [focusTrap]="true"
      position="top"
      [header]="t().site_search"
      [closeAriaLabel]="t().cancel"
      [style]="{ width: '92vw', maxWidth: '640px', marginTop: '10vh' }"
      (onShow)="focusInput()"
      (onHide)="reset()"
    >
      <div class="flex flex-col gap-3">
        <p-iconfield iconPosition="left">
          <p-inputicon class="pi pi-search" aria-hidden="true" />
          <input
            #input
            pInputText
            [fluid]="true"
            type="search"
            class="site-search-input"
            role="combobox"
            autocomplete="off"
            aria-autocomplete="list"
            aria-controls="site-search-results"
            [attr.aria-expanded]="items().length > 0"
            [attr.aria-activedescendant]="activeOptionId()"
            [attr.aria-label]="t().site_search_label"
            [attr.aria-describedby]="'site-search-keys'"
            [placeholder]="t().site_search_placeholder"
            [value]="query()"
            (input)="onInput($event)"
            (keydown)="onInputKeydown($event)"
          />
        </p-iconfield>

        <p class="sr-only" aria-live="polite" role="status">{{ status() }}</p>

        <div
          id="site-search-results"
          role="listbox"
          [attr.aria-label]="t().site_search_results"
          class="max-h-[55vh] overflow-y-auto flex flex-col gap-3"
        >
          @for (group of view(); track group.kind) {
            <div role="group" [attr.aria-labelledby]="'site-search-group-' + group.kind">
              <div
                [id]="'site-search-group-' + group.kind"
                role="presentation"
                class="px-2 pb-1 text-xs font-semibold uppercase tracking-wide text-surface-600 dark:text-surface-300"
              >
                {{ groupLabel(group.kind) }}
              </div>
              @for (entry of group.entries; track entry.item.kind + entry.item.id) {
                <div
                  role="option"
                  [id]="optionId(entry.index)"
                  [attr.aria-selected]="entry.index === activeIndex()"
                  class="flex items-center gap-3 px-2 py-2 rounded-lg cursor-pointer"
                  [class.site-search-active]="entry.index === activeIndex()"
                  (click)="select(entry.item)"
                  (mousemove)="activeIndex.set(entry.index)"
                >
                  @if (entry.item.imageUrl) {
                    <img
                      [src]="entry.item.imageUrl | resolveApiUrl"
                      alt=""
                      class="w-8 h-8 rounded-full object-cover flex-shrink-0"
                    />
                  } @else {
                    <span
                      class="w-8 h-8 rounded-full flex items-center justify-center flex-shrink-0 bg-surface-100 dark:bg-surface-700 text-surface-700 dark:text-surface-200"
                      aria-hidden="true"
                    >
                      <i [class]="entry.item.icon"></i>
                    </span>
                  }
                  <span class="flex flex-col min-w-0 flex-1">
                    <span class="truncate text-surface-900 dark:text-surface-0">{{ entry.item.label }}</span>
                    @if (entry.item.detail || entry.item.date) {
                      <span class="truncate text-sm text-surface-600 dark:text-surface-300">
                        @if (entry.item.date) {
                          {{ entry.item.date | date: 'd MMM y' }}
                        }
                        @if (entry.item.date && entry.item.detail) {
                          ·
                        }
                        {{ entry.item.detail }}
                      </span>
                    }
                  </span>
                  @if (entry.item.price !== undefined) {
                    <span class="text-sm font-semibold text-surface-700 dark:text-surface-200">
                      {{ entry.item.price | currency: 'EUR' : 'symbol' }}
                    </span>
                  }
                </div>
              }
            </div>
          }
        </div>

        @if (message(); as text) {
          <p class="px-2 text-sm text-surface-600 dark:text-surface-300">{{ text }}</p>
        }

        <p id="site-search-keys" class="px-2 text-xs text-surface-600 dark:text-surface-300 hidden md:block">
          {{ t().site_search_keys }}
        </p>
      </div>
    </p-dialog>
  `,
  styles: `
    /* Browsers draw their own clear button and rounding on search inputs; keep the theme's look. */
    .site-search-input {
      appearance: none;
    }
    .site-search-input::-webkit-search-cancel-button,
    .site-search-input::-webkit-search-decoration {
      appearance: none;
    }
    .site-search-active {
      background: var(--p-highlight-background);
      color: var(--p-highlight-color);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SiteSearchComponent {
  private readonly ls = inject(LanguageService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly http = inject(HttpClient);
  private readonly searchService = inject(SiteSearchService);
  private readonly drawer = inject(UserProfileDrawerService);
  private readonly document = inject(DOCUMENT);
  private readonly input = viewChild<ElementRef<HTMLInputElement>>('input');

  readonly t = this.ls.t;
  readonly visible = signal(false);
  readonly query = signal('');
  readonly loading = signal(false);
  readonly results = signal<SearchResultsDto | typeof FAILED | null>(null);
  readonly activeIndex = signal(0);
  /** Null until the first open probes the quotes API. */
  private readonly canAccessQuotes = signal<boolean | null>(null);

  private readonly yearInReview = inject(YearInReviewService);
  private readonly yearInReviewYear = computed(() => {
    const status = this.yearInReview.status();
    return status?.available && !status.isPreview ? (status.year ?? null) : null;
  });

  private readonly isAdmin = computed(() => this.auth.currentUser()?.roles?.includes('Admin') ?? false);

  /** The pages of the sidebar menu (including the admin pages for admins). */
  private readonly pages = computed(() =>
    flattenMenu(
      buildMenuItems(this.t(), {
        authenticated: true,
        // The header (and so this dialog) isn't shown inside the mobile app.
        embedded: false,
        canAccessQuotes: this.canAccessQuotes() ?? false,
        roles: this.auth.currentUser()?.roles ?? null,
        yearInReviewYear: this.yearInReviewYear(),
        disabledFeatures: this.auth.currentUser()?.disabledFeatures ?? [],
      }),
    ),
  );

  private readonly groups = computed(() => {
    const results = this.results();
    return buildSearchGroups(matchPages(this.pages(), this.query()), results === FAILED ? null : results);
  });

  /** The groups with each item's position in the keyboard order. */
  readonly view = computed(() => {
    let index = 0;
    return this.groups().map((group) => ({
      kind: group.kind,
      entries: group.items.map((item) => ({ item, index: index++ })),
    }));
  });

  readonly items = computed(() => this.groups().flatMap((g) => g.items));

  readonly activeOptionId = computed(() =>
    this.items().length > 0 ? this.optionId(Math.min(this.activeIndex(), this.items().length - 1)) : null,
  );

  /** The line under the results: a hint, "searching", nothing found or an error. */
  readonly message = computed(() => {
    const t = this.t();
    const query = this.query().trim();
    if (query.length < MIN_SEARCH_LENGTH) return this.items().length === 0 ? t.site_search_hint : null;
    if (this.loading()) return t.site_search_loading;
    if (this.results() === FAILED) return t.site_search_failed;
    if (this.items().length === 0) return this.ls.translate('site_search_no_results', { query });
    return null;
  });

  /** Read out by screen readers when the results change. */
  readonly status = computed(() => {
    if (this.loading()) return this.t().site_search_loading;
    if (this.query().trim().length < MIN_SEARCH_LENGTH && this.items().length === 0) return '';
    return this.items().length > 0
      ? this.ls.translate('site_search_result_count', { count: this.items().length })
      : (this.message() ?? '');
  });

  private readonly queries = new Subject<string>();

  constructor() {
    // The phone Meer page's search bar asks for the dialog through the service.
    effect(() => {
      if (this.searchService.openRequests() > 0) untracked(() => this.open());
    });
    this.queries
      .pipe(
        debounceTime(SEARCH_DEBOUNCE_MS),
        distinctUntilChanged(),
        switchMap((query) =>
          query.length < MIN_SEARCH_LENGTH
            ? of(null)
            : this.searchService.search(query).pipe(catchError(() => of(FAILED))),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((results) => {
        this.results.set(results);
        this.loading.set(false);
        this.activeIndex.set(0);
      });
  }

  open(): void {
    if (this.canAccessQuotes() === null) {
      probeQuotesAccess(this.http).subscribe((canAccess) => this.canAccessQuotes.set(canAccess));
    }
    this.visible.set(true);
  }

  close(): void {
    this.visible.set(false);
  }

  focusInput(): void {
    this.input()?.nativeElement.focus();
  }

  /** Clears the dialog for the next time it opens. */
  reset(): void {
    this.query.set('');
    this.results.set(null);
    this.loading.set(false);
    this.activeIndex.set(0);
    this.queries.next('');
  }

  onInput(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.query.set(value);
    this.activeIndex.set(0);
    const trimmed = value.trim();
    if (trimmed.length < MIN_SEARCH_LENGTH) {
      this.results.set(null);
      this.loading.set(false);
    } else {
      this.loading.set(true);
    }
    this.queries.next(trimmed);
  }

  onInputKeydown(event: KeyboardEvent): void {
    const count = this.items().length;
    switch (event.key) {
      case 'ArrowDown':
        event.preventDefault();
        if (count > 0) this.setActive((this.activeIndex() + 1) % count);
        break;
      case 'ArrowUp':
        event.preventDefault();
        if (count > 0) this.setActive((this.activeIndex() - 1 + count) % count);
        break;
      case 'Enter': {
        const item = this.items()[Math.min(this.activeIndex(), count - 1)];
        if (item) {
          event.preventDefault();
          this.select(item);
        }
        break;
      }
    }
  }

  /** Ctrl+K / Cmd+K opens the search anywhere. */
  onDocumentKeydown(event: KeyboardEvent): void {
    if ((event.ctrlKey || event.metaKey) && !event.altKey && event.key.toLowerCase() === 'k') {
      event.preventDefault();
      if (this.visible()) {
        this.focusInput();
      } else {
        this.open();
      }
    }
  }

  select(item: SearchResultItem): void {
    this.close();
    switch (item.kind) {
      case 'page':
        void this.router.navigateByUrl(item.link ?? '/');
        break;
      case 'member':
        // Like the users overview: the profile drawer.
        this.drawer.open(item.id);
        break;
      case 'event':
        void this.router.navigate(['/events', item.id]);
        break;
      case 'quote':
        void this.router.navigate(['/quotes', item.id]);
        break;
      case 'product':
        void this.router.navigateByUrl(this.isAdmin() ? '/admin/products' : '/pos');
        break;
    }
  }

  optionId(index: number): string {
    return `site-search-option-${index}`;
  }

  groupLabel(kind: SearchResultKind): string {
    const t = this.t();
    switch (kind) {
      case 'page':
        return t.site_search_group_page;
      case 'member':
        return t.site_search_group_member;
      case 'event':
        return t.site_search_group_event;
      case 'quote':
        return t.site_search_group_quote;
      case 'product':
        return t.site_search_group_product;
    }
  }

  private setActive(index: number): void {
    this.activeIndex.set(index);
    this.document.getElementById(this.optionId(index))?.scrollIntoView({ block: 'nearest' });
  }
}
