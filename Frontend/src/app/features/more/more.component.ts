import { CurrencyPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { LanguageService } from '../../core/services/language.service';
import { EmbeddedService } from '../../core/services/embedded.service';
import { buildMenuItems, probeQuotesAccess } from '../../layout/sidebar/menu-items';
import { SiteSearchService } from '../../layout/site-search/site-search.service';
import { ResolveApiUrlPipe } from '../../shared/pipes/resolve-api-url.pipe';
import { YearInReviewService } from '../year-in-review/services/year-in-review.service';

/** Pages with a tab of their own in the phone tab bar, which the Meer page leaves out (like the app's Meer tab). */
const TAB_PAGES = new Set(['/pos', '/orders/saldo', '/events', '/profile']);

interface MoreEntry { label: string; icon: string; path: string }
interface MoreSection { title: string; entries: MoreEntry[] }

/**
 * Meer: the phone tab bar's last tab, like the app's Meer tab (Mobile Presentation's Navigation/MoreMenu). A search
 * bar that opens the site search, a card that opens your profile, then the side menu's pages in groups, minus the
 * pages that have a tab. Built from the same buildMenuItems as the sidebar, so the two stay in step.
 */
@Component({
  selector: 'app-more',
  imports: [CurrencyPipe, RouterLink, ResolveApiUrlPipe],
  template: `
    <div class="mx-auto max-w-xl flex flex-col gap-5 pb-4">
      <h1 class="text-2xl font-bold text-surface-900 dark:text-surface-0 m-0">{{ ls.t().tabbar_more }}</h1>

      @if (canSearch()) {
        <button type="button" class="search" aria-haspopup="dialog" (click)="search.requestOpen()">
          <i class="pi pi-search" aria-hidden="true"></i>
          <span>{{ ls.t().more_search }}</span>
        </button>
      }

      @if (me(); as user) {
        <a routerLink="/profile" class="card row profile">
          @if (user.profilePictureUrl) {
            <img [src]="user.profilePictureUrl | resolveApiUrl" alt="" class="avatar" />
          } @else {
            <span class="avatar initials" aria-hidden="true">{{ initials() }}</span>
          }
          <span class="flex-1 min-w-0">
            <span class="block font-semibold truncate">{{ user.fullName }}</span>
            <span class="block text-sm text-muted">
              {{ ls.t().more_view_profile }}
              @if (showsSaldo()) {
                · <span [class.negative]="(user.saldo ?? 0) < 0">{{ user.saldo ?? 0 | currency: 'EUR' : 'symbol' : '1.2-2' : 'nl-NL' }}</span>
              }
            </span>
          </span>
          <i class="pi pi-chevron-right text-muted" aria-hidden="true"></i>
        </a>
      }

      @for (section of sections(); track section.title) {
        <section [attr.aria-labelledby]="'more-' + $index">
          <h2 class="section-title" [id]="'more-' + $index">{{ section.title }}</h2>
          <ul class="card list">
            @for (entry of section.entries; track entry.path) {
              <li>
                <a [routerLink]="entry.path" class="row">
                  <i [class]="entry.icon + ' entry-icon'" aria-hidden="true"></i>
                  <span class="flex-1">{{ entry.label }}</span>
                  <i class="pi pi-chevron-right text-muted" aria-hidden="true"></i>
                </a>
              </li>
            }
          </ul>
        </section>
      }

      <button type="button" class="card row logout" (click)="auth.logout()">
        <i class="pi pi-sign-out entry-icon" aria-hidden="true"></i>
        <span class="flex-1 text-left">{{ ls.t().logout }}</span>
      </button>
    </div>
  `,
  styles: `
    .card { background: var(--p-surface-0); border: 1px solid var(--p-surface-200); border-radius: 1rem; }
    :host-context(.dark) .card { background: var(--p-surface-900); border-color: var(--p-surface-700); }
    .list { list-style: none; margin: 0; padding: 0; overflow: hidden; }
    .list li + li { border-top: 1px solid var(--p-surface-100); }
    :host-context(.dark) .list li + li { border-color: var(--p-surface-800); }
    .row { display: flex; align-items: center; gap: .875rem; padding: .875rem 1rem; color: inherit; text-decoration: none; width: 100%; min-height: 3rem; }
    .row:hover { background: var(--p-surface-50); }
    :host-context(.dark) .row:hover { background: var(--p-surface-800); }
    .row:focus-visible { outline: 2px solid var(--p-primary-color); outline-offset: -2px; }
    .entry-icon { color: var(--p-primary-color); font-size: 1.125rem; width: 1.25rem; text-align: center; }
    .section-title { font-size: .8125rem; font-weight: 600; text-transform: uppercase; letter-spacing: .04em; color: var(--p-text-muted-color); margin: 0 0 .5rem .25rem; }
    .text-muted { color: var(--p-text-muted-color); }
    .avatar { width: 3rem; height: 3rem; border-radius: 9999px; object-fit: cover; flex: none; }
    .initials { display: grid; place-items: center; background: var(--p-primary-100); color: var(--p-primary-700); font-weight: 700; font-size: 1.25rem; }
    .search { display: flex; align-items: center; gap: .625rem; width: 100%; padding: .75rem 1rem; border-radius: .75rem; border: 1px solid var(--p-surface-200); background: var(--p-surface-100); color: var(--p-text-muted-color); text-align: left; }
    :host-context(.dark) .search { background: var(--p-surface-800); border-color: var(--p-surface-700); }
    .search:focus-visible { outline: 2px solid var(--p-primary-color); }
    .logout { color: var(--p-red-600); }
    :host-context(.dark) .logout { color: var(--p-red-400); }
    .negative { color: var(--p-red-600); }
    :host-context(.dark) .negative { color: var(--p-red-400); }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class MoreComponent {
  protected readonly auth = inject(AuthService);
  protected readonly ls = inject(LanguageService);
  protected readonly search = inject(SiteSearchService);
  private readonly http = inject(HttpClient);
  private readonly yearInReview = inject(YearInReviewService);
  private readonly embedded = inject(EmbeddedService).isEmbedded;
  private readonly canAccessQuotes = signal(false);

  protected readonly me = this.auth.currentUser;
  protected readonly initials = computed(() => (this.me()?.fullName ?? '?').substring(0, 1));
  private readonly roles = computed(() => this.me()?.roles ?? []);
  /** The site search is for members and admins, like the header's button. */
  protected readonly canSearch = computed(() => this.roles().some(r => r === 'User' || r === 'Admin'));
  protected readonly showsSaldo = computed(() => !this.me()?.membershipPending && !this.roles().includes('Kiosk'));

  protected readonly sections = computed<MoreSection[]>(() => {
    const status = this.yearInReview.status();
    return buildMenuItems(this.ls.t(), {
      authenticated: this.auth.isAuthenticated(),
      embedded: this.embedded,
      canAccessQuotes: this.canAccessQuotes(),
      roles: this.me()?.roles ?? null,
      membershipPending: this.me()?.membershipPending ?? false,
      yearInReviewYear: status?.available && !status.isPreview ? (status.year ?? null) : null,
      disabledFeatures: this.me()?.disabledFeatures ?? [],
    })
      .map(group => ({
        title: group.label ?? '',
        entries: (group.items ?? [])
          .map(item => ({ label: item.label ?? '', icon: item.icon ?? 'pi pi-circle', path: String(item.routerLink ?? '') }))
          .filter(entry => entry.path && !TAB_PAGES.has(entry.path)),
      }))
      .filter(section => section.entries.length > 0);
  });

  constructor() {
    effect(() => {
      if (this.me() && !this.me()?.membershipPending) {
        untracked(() => probeQuotesAccess(this.http).subscribe(canAccess => this.canAccessQuotes.set(canAccess)));
      }
    });
  }
}
