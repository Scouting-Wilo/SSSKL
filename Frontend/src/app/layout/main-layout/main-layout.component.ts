import { Component, ChangeDetectionStrategy, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationStart, Router, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { SidebarComponent } from '../sidebar/sidebar.component';
import { HeaderComponent } from '../header/header.component';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { Toast } from '@openng/optimus-ui/toast';
import { ConfirmDialog } from '@openng/optimus-ui/confirmdialog';
import { BottomTabBarComponent } from '../bottom-tab-bar/bottom-tab-bar.component';
import { EmbeddedService } from '../../core/services/embedded.service';
import { SecondFactorBannerComponent } from '../../shared/components/second-factor-banner/second-factor-banner.component';
import { AuthService } from '../../core/auth/auth.service';
import { PENDING_ALLOWED_PATHS } from '../../core/auth/membership.guard';
import { MembershipProblemService } from '../../core/interceptors/membership-problem.interceptor';
import { LanguageService } from '../../core/services/language.service';

@Component({
  selector: 'app-main-layout',
  imports: [RouterOutlet, SidebarComponent, HeaderComponent, Toast, ConfirmDialog, SecondFactorBannerComponent, BottomTabBarComponent],
  template: `
    <div class="layout-container bg-surface-50 dark:bg-surface-950" [class.embedded]="embedded">
      <p-toast [position]="embedded ? 'bottom-center' : 'bottom-left'" />
      <p-confirm-dialog />
      <!-- In the mobile app the native tab bar and "Meer" page replace the header and menu. -->
      @if (!embedded) {
        <app-sidebar [isOpen]="isSidebarOpen()" (closed)="isSidebarOpen.set(false)" />
      }
      <div class="main-wrapper">
        @if (!embedded) {
          <app-header [isSidebarOpen]="isSidebarOpen()" (menuToggled)="toggleSidebar()" />
        }
        <main class="content-area">
          <app-second-factor-banner />
          <router-outlet />
        </main>
        @if (!embedded) {
          <app-bottom-tab-bar (moreClicked)="toggleSidebar()" />
        }
      </div>
    </div>
  `,
  styles: `
    .layout-container {
      display: flex;
      height: 100vh;
      height: 100dvh; /* phones: keep the bottom tab bar above the browser's toolbar */
      overflow: hidden;
      position: relative;
    }
    .main-wrapper {
      flex: 1;
      display: flex;
      flex-direction: column;
      min-width: 0; /* Prevents flex flex-child from overflowing */
    }
    .content-area {
      flex: 1;
      padding: 2rem;
      overflow-y: auto;

      & ::ng-deep > * {
        display: block;
        animation: fadeIn 0.3s ease-out;
      }
    }
    @keyframes fadeIn {
      from { opacity: 0; transform: translateY(10px); }
      to { opacity: 1; transform: translateY(0); }
    }
    @media (max-width: 768px) {
      .content-area {
        padding: 1rem;
      }
    }
    /* Phones: keep toasts above the bottom tab bar. */
    @media (max-width: 767px) {
      .layout-container:not(.embedded) ::ng-deep .p-toast-bottom-left {
        bottom: calc(4.5rem + env(safe-area-inset-bottom)) !important;
      }
    }
    /* Mobile app: no browser chrome, so behave like a native scroll view. */
    .embedded {
      height: 100dvh;
    }
    .embedded .content-area {
      padding: 0.5rem 1rem calc(1.5rem + env(safe-area-inset-bottom));
      overscroll-behavior-y: contain;
      -webkit-overflow-scrolling: touch;
      -webkit-tap-highlight-color: transparent;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MainLayoutComponent {
  protected readonly embedded = inject(EmbeddedService).isEmbedded;
  isSidebarOpen = signal(false);

  constructor() {
    const router = inject(Router);
    // The layout's confirm dialog outlives the page that asked; don't leave it open on the next page.
    const confirmation = inject(ConfirmationService);
    router
      .events.pipe(
        filter((event) => event instanceof NavigationStart),
        takeUntilDestroyed(),
      )
      .subscribe(() => confirmation.close());

    // The API refuses pending and read-only accounts with a Dutch reason: show it instead of a broken page.
    const messages = inject(MessageService);
    const ls = inject(LanguageService);
    inject(MembershipProblemService)
      .problems$.pipe(takeUntilDestroyed())
      .subscribe((problem) =>
        messages.add({ severity: 'warn', summary: ls.t().error, detail: problem.detail || ls.t().membership_pending_title }),
      );

    // An account that turns out to wait for approval (e.g. right after signing in) goes to the pending page.
    const auth = inject(AuthService);
    effect(() => {
      if (auth.currentUser()?.membershipPending !== true) return;
      const path = router.url.split(/[?#]/)[0];
      if (!PENDING_ALLOWED_PATHS.some((allowed) => path === allowed || path.startsWith(allowed + '/'))) {
        void router.navigate(['/pending']);
      }
    });
  }

  toggleSidebar() {
    this.isSidebarOpen.update(open => !open);
  }
}
