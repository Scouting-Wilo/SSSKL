import {
  untracked,
  Component,
  ChangeDetectionStrategy,
  input,
  output,
  inject,
  computed,
  signal,
  effect,
} from '@angular/core';
import { MenuModule } from '@openng/optimus-ui/menu';
import { MenuItem } from '@openng/optimus-ui/api';
import { CommonModule } from '@angular/common';
import { AvatarModule } from '@openng/optimus-ui/avatar';
import { RouterModule, Router, NavigationEnd } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { filter } from 'rxjs';
import { AdminOverviewService } from '../../features/admin/services/admin-overview.service';
import { HttpClient } from '@angular/common/http';
import { AuthService } from '../../core/auth/auth.service';
import { LanguageService } from '../../core/services/language.service';
import { BrandingComponent } from '../../shared/components/branding/branding.component';
import { buildMenuItems, probeQuotesAccess } from './menu-items';
import { ResolveApiUrlPipe } from '../../shared/pipes/resolve-api-url.pipe';
import { EmbeddedService } from '../../core/services/embedded.service';
import { YearInReviewService, hasYearInReview } from '../../features/year-in-review/services/year-in-review.service';

@Component({
  selector: 'app-sidebar',
  imports: [
    CommonModule,
    MenuModule,
    AvatarModule,
    RouterModule,
    BrandingComponent,
    ResolveApiUrlPipe,
  ],
  template: `
    @if (isOpen()) {
      <div class="mobile-overlay" (click)="closed.emit()"></div>
    }

    <aside class="sidebar" [class.sidebar-open]="isOpen()">
      <div class="logo">
        <app-branding />
      </div>
      <div class="flex-1 overflow-y-auto min-h-0 custom-scrollbar">
        <p-menu
          [model]="items()"
          styleClass="w-full border-none bg-transparent"
          (click)="closed.emit()"
        />
      </div>

      <div class="pb-4 flex flex-col">
        @if (authService.isAuthenticated()) {
          <div
            class="flex items-center gap-3 px-6 py-3 cursor-pointer text-surface-200 hover:text-white hover:bg-surface-700 transition-colors"
            (click)="openOwnProfile()"
          >
            <p-avatar
              [image]="
                ($safeNavigationMigration(authService.currentUser()?.profilePictureUrl)
                  | resolveApiUrl) || undefined
              "
              [label]="
                !authService.currentUser()?.profilePictureUrl
                  ? $safeNavigationMigration(authService.currentUser()?.fullName?.substring(0, 1))
                  : undefined
              "
              shape="circle"
              class="w-8 h-8 flex-shrink-0"
            ></p-avatar>
            <span class="font-medium truncate">{{
              authService.currentUser()?.fullName ?? authService.currentUser()?.userName
            }}</span>
          </div>

          <a
            class="flex items-center gap-3 px-6 py-3 cursor-pointer text-red-500 hover:text-red-400 hover:bg-surface-700 transition-colors"
            (click)="authService.logout(); closed.emit()"
            style="text-decoration: none;"
          >
            <div class="w-8 h-8 flex items-center justify-center">
              <i class="pi pi-sign-out text-lg"></i>
            </div>
            <span class="font-medium">{{ ls.t().logout }}</span>
          </a>
        } @else {
          <a
            class="flex items-center gap-3 px-6 py-3 cursor-pointer hover:bg-surface-700 transition-colors"
            [routerLink]="['/login']"
            [queryParams]="{ returnUrl: router.url }"
            style="text-decoration: none; color: var(--p-primary-color, #3b82f6);"
            (click)="closed.emit()"
          >
            <div class="w-8 h-8 flex items-center justify-center">
              <i class="pi pi-sign-in text-lg"></i>
            </div>
            <span class="font-medium">{{ ls.t().login }}</span>
          </a>

          <a
            class="flex items-center gap-3 px-6 py-3 cursor-pointer text-surface-200 hover:text-white hover:bg-surface-700 transition-colors"
            [routerLink]="['/register']"
            style="text-decoration: none;"
            (click)="closed.emit()"
          >
            <div class="w-8 h-8 flex items-center justify-center">
              <i class="pi pi-user-plus text-lg"></i>
            </div>
            <span class="font-medium">{{ ls.t().register }}</span>
          </a>
        }
      </div>
    </aside>
  `,
  styles: `
    .sidebar {
      width: 250px;
      height: 100vh;
      background-color: var(--p-surface-900, #1e293b);
      color: white;
      display: flex;
      flex-direction: column;
      flex-shrink: 0;
      transition: transform 0.3s ease;
      z-index: 1000;
      overflow: hidden;
    }
    .logo {
      height: 64px;
      display: flex;
      align-items: center;
      padding: 0 1.5rem;
      border-bottom: 1px solid var(--p-surface-700, #334155);
      box-sizing: border-box;
    }
    .mobile-overlay {
      display: none;
      position: fixed;
      top: 0;
      left: 0;
      right: 0;
      bottom: 0;
      background: rgba(0, 0, 0, 0.5);
      z-index: 999;
    }
    :host ::ng-deep .p-menu {
      background: transparent !important;
      border: 0 !important;
      padding: 1rem 0;
      height: auto !important;
    }
    :host ::ng-deep .p-menu .p-menu-item-link {
      background: transparent !important;
      color: var(--p-surface-200, #cbd5e1) !important;
      padding: 0.75rem 1.5rem;
    }
    :host ::ng-deep .p-menu .p-menu-item-link:hover {
      background: var(--p-surface-700, #334155) !important;
      color: white !important;
    }
    :host ::ng-deep .p-menu .menu-count {
      margin-left: auto;
    }
    :host ::ng-deep .p-menu .p-menu-item-icon {
      color: var(--p-surface-200, #cbd5e1) !important;
    }
    :host ::ng-deep .p-menu .p-menu-item-link.p-menu-item-link-active,
    :host ::ng-deep .p-menu .p-menu-item-link.router-link-active,
    :host ::ng-deep .p-menu .p-highlight > .p-menu-item-link {
      background: var(--p-surface-800, #1e293b) !important;
      color: var(--p-primary-color, #3b82f6) !important;
      border-right: 3px solid var(--p-primary-color, #3b82f6);
    }
    :host ::ng-deep .p-menu .p-menu-item-link.p-menu-item-link-active .p-menu-item-icon,
    :host ::ng-deep .p-menu .p-menu-item-link.router-link-active .p-menu-item-icon,
    :host ::ng-deep .p-menu .p-highlight > .p-menu-item-link .p-menu-item-icon {
      color: var(--p-primary-color, #3b82f6) !important;
    }

    @media (max-width: 768px) {
      .sidebar {
        position: fixed;
        left: 0;
        top: 0;
        transform: translateX(-100%);
      }
      .sidebar.sidebar-open {
        transform: translateX(0);
      }
      .mobile-overlay {
        display: block;
      }
    }

    .custom-scrollbar {
      scrollbar-width: thin;
      scrollbar-color: var(--p-surface-600) transparent;
    }
    .custom-scrollbar::-webkit-scrollbar {
      width: 4px;
    }
    .custom-scrollbar::-webkit-scrollbar-track {
      background: transparent;
    }
    .custom-scrollbar::-webkit-scrollbar-thumb {
      background: var(--p-surface-600, #475569);
      border-radius: 10px;
    }
    .custom-scrollbar::-webkit-scrollbar-thumb:hover {
      background: var(--p-primary-500, #3b82f6);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SidebarComponent {
  authService = inject(AuthService);
  ls = inject(LanguageService);
  private readonly http = inject(HttpClient);
  public router = inject(Router);
  private readonly embedded = inject(EmbeddedService).isEmbedded;
  private readonly yearInReview = inject(YearInReviewService);
  isOpen = input<boolean>(false);
  closed = output<void>();

  canAccessQuotes = signal<boolean>(false);
  private readonly adminOverview = inject(AdminOverviewService);

  constructor() {
    effect(() => {
      const isInitialized = this.authService.isInitialized();
      const currentUser = this.authService.currentUser();
      const isAuthenticated = this.authService.isAuthenticated();

      if (!isAuthenticated || (isInitialized && !currentUser)) {
        this.canAccessQuotes.set(false);
        this.yearInReview.clearStatus();
        return;
      }

      if (isInitialized && currentUser?.roles.includes('Admin')) {
        untracked(() => this.adminOverview.refreshTodo(true).subscribe());
      } else {
        untracked(() => this.adminOverview.clear());
      }

      if (isInitialized && currentUser) {
        this.checkQuotesAccess();
        if (hasYearInReview(currentUser.roles) && !currentUser.membershipPending) this.yearInReview.refreshStatus();
        else this.yearInReview.clearStatus();
      }
    });
  }

  /** Admins: the menu counts follow along as they move around (at most once a minute). */
  private readonly refreshTodoOnNavigation = this.router.events
    .pipe(filter((e) => e instanceof NavigationEnd), takeUntilDestroyed())
    .subscribe(() => {
      if (this.authService.currentUser()?.roles.includes('Admin')) this.adminOverview.refreshTodo().subscribe();
    });

  private checkQuotesAccess() {
    probeQuotesAccess(this.http).subscribe((canAccess) => this.canAccessQuotes.set(canAccess));
  }

  /** The user card opens your profile page (in the app: the Profiel tab). */
  openOwnProfile() {
    if (this.authService.currentUser()) {
      void this.router.navigate(['/profile']);
      this.closed.emit();
    }
  }
  /** Shown in the menu while members can open it (admins only see their preview on the page itself). */
  private readonly yearInReviewYear = computed(() => {
    const status = this.yearInReview.status();
    return status?.available && !status.isPreview ? (status.year ?? null) : null;
  });

  items = computed<MenuItem[]>(() =>
    buildMenuItems(this.ls.t(), {
      authenticated: this.authService.isAuthenticated(),
      embedded: this.embedded,
      canAccessQuotes: this.canAccessQuotes(),
      roles: this.authService.currentUser()?.roles ?? null,
      membershipPending: this.authService.currentUser()?.membershipPending ?? false,
      yearInReviewYear: this.yearInReviewYear(),
      disabledFeatures: this.authService.currentUser()?.disabledFeatures ?? [],
      adminTodo: this.adminOverview.todo(),
    }),
  );
}
