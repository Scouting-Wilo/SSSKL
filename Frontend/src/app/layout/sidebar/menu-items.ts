import { HttpClient } from '@angular/common/http';
import { MenuItem } from '@openng/optimus-ui/api';
import { Observable, catchError, map, of } from 'rxjs';
import { LanguageService } from '../../core/services/language.service';
import { AppFeature } from '../../core/services/feature-switches';

type Texts = ReturnType<LanguageService['t']>;

export interface MenuOptions {
  authenticated: boolean;
  /** Inside the mobile app, which has its own POS tab. */
  embedded: boolean;
  canAccessQuotes: boolean;
  /** The signed-in user's roles; null while the user isn't loaded. */
  roles: string[] | null;
  /** A self-registered account waiting for approval: the API refuses it everything else. */
  membershipPending?: boolean;
  /** The year of the Jaaroverzicht while it can be opened; null otherwise. */
  yearInReviewYear?: number | null;
  /** The features admins switched off (`disabledFeatures` on GET /me): their pages are left out. */
  disabledFeatures?: readonly string[];
  /** Admins: what waits for them (GET /api/v1/admin/todo), shown as counts on the admin entries; null: no counts. */
  adminTodo?: AdminTodoCounts | null;
}

/** The parts of the admin "Te doen" counts the menu shows. */
export interface AdminTodoCounts {
  total: number;
  pendingAccounts: number;
  openCorrections: number;
  lowStockProducts: number;
}

/** A count on a menu entry: nothing at 0, "99+" above 99. */
export function menuBadge(count: number | undefined): Pick<MenuItem, 'badge' | 'badgeStyleClass'> {
  if (!count) return {};
  return { badge: count > 99 ? '99+' : String(count), badgeStyleClass: 'menu-count' };
}

/** The sidebar menu: groups of pages. The site search matches pages from it too. */
export function buildMenuItems(t: Texts, options: MenuOptions): MenuItem[] {
  const baseItems: MenuItem[] = [];

  if (!options.authenticated) {
    baseItems.push({
      label: t.main,
      items: [
        {
          label: t.homepage,
          icon: 'pi pi-home',
          routerLink: '/',
          routerLinkActiveOptions: { exact: true },
        },
        { label: t.leaderboard, icon: 'pi pi-chart-bar', routerLink: '/leaderboard' },
      ],
    });
    return baseItems;
  }

  if (options.membershipPending) {
    baseItems.push({
      label: t.general,
      items: [
        { label: t.membership_pending_menu, icon: 'pi pi-hourglass', routerLink: '/pending' },
        { label: t.about, icon: 'pi pi-info-circle', routerLink: '/about' },
        { label: t.settings, icon: 'pi pi-cog', routerLink: '/settings' },
      ],
    });
    return baseItems;
  }

  const on = (feature: AppFeature) => !options.disabledFeatures?.includes(feature);
  baseItems.push({
    label: t.general,
    items: [
      // The mobile app has a native POS tab.
      ...(options.embedded ? [] : [{ label: t.order, icon: 'pi pi-shopping-cart', routerLink: '/pos' }]),
      ...(options.yearInReviewYear && on('yearInReview')
        ? [{ label: t.yir_menu.replace('{year}', String(options.yearInReviewYear)), icon: 'pi pi-gift', routerLink: '/jaaroverzicht' }]
        : []),
      { label: t.my_orders, icon: 'pi pi-history', routerLink: '/orders/personal' },
      { label: t.my_saldo, icon: 'pi pi-wallet', routerLink: '/orders/saldo' },
      ...(canTransfer(options.roles) && on('saldoTransfers') ? [{ label: t.saldo_transfer, icon: 'pi pi-send', routerLink: '/orders/transfer' }] : []),
      ...(on('events') ? [{ label: t.events, icon: 'pi pi-calendar', routerLink: '/events' }] : []),
      ...(options.canAccessQuotes && on('quotes') ? [{ label: t.quotes, icon: 'pi pi-comment', routerLink: '/quotes' }] : []),
      ...(canTransfer(options.roles) && on('productWishes') ? [{ label: t.product_wishes, icon: 'pi pi-lightbulb', routerLink: '/product-wishes' }] : []),
      ...(canTransfer(options.roles) && on('giftDraws') ? [{ label: t.gift_draws, icon: 'pi pi-gift', routerLink: '/lootjes' }] : []),
      ...(on('achievements') ? [{ label: t.achievements, icon: 'pi pi-verified', routerLink: '/achievements' }] : []),
      { label: t.leaderboard, icon: 'pi pi-chart-bar', routerLink: '/leaderboard' },
      { label: t.user_overview, icon: 'pi pi-users', routerLink: '/users' },
      { label: t.discover_menu, icon: 'pi pi-sparkles', routerLink: '/discover' },
      { label: t.about, icon: 'pi pi-info-circle', routerLink: '/about' },
      { label: t.settings, icon: 'pi pi-cog', routerLink: '/settings' },
    ],
  });

  if (options.roles) {
    const isAdmin = options.roles.includes('Admin');
    const isKiosk = options.roles.includes('Kiosk');

    const adminItems: MenuItem[] = [];

    const todo = isAdmin ? options.adminTodo : null;
    if (isAdmin) {
      adminItems.push({ label: t.admin_todo, icon: 'pi pi-inbox', routerLink: '/admin/todo', ...menuBadge(todo?.total) });
    }

    if (isAdmin || isKiosk) {
      adminItems.push({ label: t.orders, icon: 'pi pi-list', routerLink: '/admin/orders', ...menuBadge(todo?.openCorrections) });
    }

    if (isAdmin) {
      adminItems.push(
        { label: t.treasury, icon: 'pi pi-chart-line', routerLink: '/admin/treasury' },
        { label: t.products, icon: 'pi pi-box', routerLink: '/admin/products', ...menuBadge(todo?.lowStockProducts) },
        { label: t.top_ups, icon: 'pi pi-wallet', routerLink: '/admin/topups' },
        { label: t.charge_members, icon: 'pi pi-receipt', routerLink: '/admin/charges' },
        { label: t.users, icon: 'pi pi-users', routerLink: '/admin/users', ...menuBadge(todo?.pendingAccounts) },
        { label: t.invites_menu, icon: 'pi pi-qrcode', routerLink: '/admin/invites' },
        { label: t.roles, icon: 'pi pi-id-card', routerLink: '/admin/roles' },
        ...(on('achievements') ? [{ label: t.achievements, icon: 'pi pi-verified', routerLink: '/admin/achievements' }] : []),
        { label: t.announcements, icon: 'pi pi-megaphone', routerLink: '/admin/announcements' },
        { label: t.live_display_memes, icon: 'pi pi-images', routerLink: '/admin/live-display-memes' },
        { label: t.send_notification, icon: 'pi pi-bell', routerLink: '/admin/notifications' },
        { label: t.audit_log, icon: 'pi pi-history', routerLink: '/admin/audit' },
        {
          label: t.global_settings,
          icon: 'pi pi-info-circle',
          routerLink: '/admin/global-settings',
        },
      );
    }

    if (adminItems.length > 0) {
      baseItems.push({
        label: t.admin,
        items: adminItems,
      });
    }
  }

  return baseItems;
}

/** Members, admins and review accounts (which only look) have "Saldo overmaken" and "Productwensen"; kiosk accounts don't. */
function canTransfer(roles: string[] | null): boolean {
  return !!roles && roles.some(r => r === 'User' || r === 'Admin' || r === 'Reviewer');
}

/**
 * Whether the user may use the quotes feature, by probing the quotes API:
 * 200 = accessible, 403 = role-restricted, anything else = allow through.
 */
export function probeQuotesAccess(http: HttpClient): Observable<boolean> {
  return http.get('/api/v1/quote', { params: { skip: '0', take: '1' } }).pipe(
    map(() => true),
    catchError((err: { status?: number }) => of(err?.status !== 403)),
  );
}
