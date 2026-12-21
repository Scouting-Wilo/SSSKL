import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, effect, inject, output } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { FeatureSwitchService } from '../../core/services/feature-switches';
import { LanguageService } from '../../core/services/language.service';
import { NotificationService } from '../../core/services/notification.service';
import { NotificationDrawerService } from '../../core/services/notification-drawer.service';

/** Roles that get the tab bar: members, admins and review accounts. Kiosks (shared screens) and pending guests don't. */
const TAB_BAR_ROLES = ['User', 'Admin', 'Reviewer'];

/**
 * The main navigation on phones, like the app's tab bar: Bestellen, Saldo, Evenementen, Meldingen (with the unread
 * count) and Meer (the side menu). Hidden from md up, where the sidebar is always there, on kiosk accounts, for
 * accounts waiting for approval, and in embedded mode (the app has its own tabs; the layout leaves it out).
 */
@Component({
  selector: 'app-bottom-tab-bar',
  imports: [RouterLink, RouterLinkActive],
  template: `
    @if (visible()) {
      <nav class="tab-bar" [attr.aria-label]="ls.t().tabbar_label">
        <a class="tab" routerLink="/pos" routerLinkActive="active" ariaCurrentWhenActive="page">
          <i class="pi pi-shopping-cart" aria-hidden="true"></i><span>{{ ls.t().order }}</span>
        </a>
        <a class="tab" routerLink="/orders/saldo" routerLinkActive="active" ariaCurrentWhenActive="page">
          <i class="pi pi-wallet" aria-hidden="true"></i><span>{{ ls.t().tabbar_saldo }}</span>
        </a>
        @if (features.isEnabled('events')) {
          <a class="tab" routerLink="/events" routerLinkActive="active" ariaCurrentWhenActive="page">
            <i class="pi pi-calendar" aria-hidden="true"></i><span>{{ ls.t().events }}</span>
          </a>
        }
        <button type="button" class="tab" [class.active]="drawer.drawerVisible()" aria-haspopup="dialog"
          [attr.aria-label]="notificationsLabel()" (click)="drawer.open()">
          <span class="icon-wrap">
            <i class="pi pi-bell" aria-hidden="true"></i>
            @if (unreadBadge(); as badge) {
              <span class="badge" aria-hidden="true">{{ badge }}</span>
            }
          </span>
          <span aria-hidden="true">{{ ls.t().tabbar_notifications }}</span>
        </button>
        <button type="button" class="tab" aria-haspopup="menu" (click)="moreClicked.emit()">
          <i class="pi pi-bars" aria-hidden="true"></i><span>{{ ls.t().tabbar_more }}</span>
        </button>
      </nav>
    }
  `,
  styles: `
    .tab-bar {
      display: flex;
      align-items: stretch;
      justify-content: space-around;
      border-top: 1px solid var(--p-surface-200);
      background: var(--p-surface-0);
      /* Keep the tabs clear of the phone's own home indicator / gesture bar: at least .5rem below them,
         more where the browser reports a safe area. Keep in step with --tab-bar-height in styles.css. */
      padding-bottom: max(.5rem, env(safe-area-inset-bottom));
      flex: none;
    }
    @media (min-width: 768px) { .tab-bar { display: none; } }
    :host-context(.dark) .tab-bar { background: var(--p-surface-900); border-top-color: var(--p-surface-700); }
    .tab {
      flex: 1 1 0;
      min-width: 0;
      min-height: 4rem;
      display: flex;
      flex-direction: column;
      align-items: center;
      justify-content: center;
      gap: .25rem;
      padding: .5rem 0 .375rem;
      font: inherit;
      font-size: clamp(.6875rem, 3.2vw, .75rem);
      font-weight: 500;
      letter-spacing: -.01em;
      line-height: 1.1;
      color: var(--p-surface-600);
      background: none;
      border: 0;
      text-decoration: none;
      cursor: pointer;
      -webkit-tap-highlight-color: transparent;
    }
    :host-context(.dark) .tab { color: var(--p-surface-300); }
    .tab span { max-width: 100%; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
    .tab .pi { font-size: 1.5rem; }
    .tab.active { color: var(--p-primary-700); }
    :host-context(.dark) .tab.active { color: var(--p-primary-300); }
    .tab:focus-visible { outline: 2px solid var(--p-primary-500); outline-offset: -3px; border-radius: .5rem; }
    .icon-wrap { position: relative; display: inline-flex; overflow: visible !important; }
    .badge {
      position: absolute; top: -.375rem; right: -.75rem;
      min-width: 1.125rem; height: 1.125rem; padding: 0 .25rem; border-radius: 999px;
      background: var(--p-red-600); color: #fff; font-size: .625rem; line-height: 1.125rem; text-align: center;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BottomTabBarComponent {
  private readonly auth = inject(AuthService);
  private readonly notifications = inject(NotificationService);
  protected readonly drawer = inject(NotificationDrawerService);
  readonly ls = inject(LanguageService);
  protected readonly features = inject(FeatureSwitchService);

  /** Meer: open the side menu. */
  readonly moreClicked = output<void>();

  readonly visible = computed(() => {
    const user = this.auth.currentUser();
    if (!user || user.membershipPending) return false;
    const roles = user.roles ?? [];
    return !roles.includes('Kiosk') && roles.some(role => TAB_BAR_ROLES.includes(role));
  });

  constructor() {
    // Lets fixed bottom sheets (the POS pay panel) move up above the bar: see styles.css.
    const root = inject(DOCUMENT).documentElement;
    effect(() => root.classList.toggle('has-tab-bar', this.visible()));
    inject(DestroyRef).onDestroy(() => root.classList.remove('has-tab-bar'));
  }

  readonly unreadBadge = computed(() => {
    const count = this.notifications.unreadCount();
    return count > 9 ? '9+' : count > 0 ? String(count) : null;
  });

  readonly notificationsLabel = computed(() => {
    const count = this.notifications.unreadCount();
    return count > 0
      ? this.ls.translate('tabbar_notifications_unread', { count })
      : this.ls.t().tabbar_notifications;
  });
}
