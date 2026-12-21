import { Component, ChangeDetectionStrategy, output, input, inject, OnInit, computed } from '@angular/core';
import { ToolbarModule } from '@openng/optimus-ui/toolbar';
import { AvatarModule } from '@openng/optimus-ui/avatar';
import { ButtonModule } from '@openng/optimus-ui/button';
import { BadgeModule } from '@openng/optimus-ui/badge';
import { CommonModule } from '@angular/common';
import { RouterLink, Router, NavigationEnd } from '@angular/router';
import { filter } from 'rxjs/operators';
import { AuthService } from '../../core/auth/auth.service';
import { LanguageService } from '../../core/services/language.service';
import { NotificationService } from '../../core/services/notification.service';
import { NotificationDrawerComponent } from '../../shared/components/notification-drawer/notification-drawer.component';
import { BrandingComponent } from '../../shared/components/branding/branding.component';
import { NotificationDrawerService } from '../../core/services/notification-drawer.service';
import { SiteSearchComponent } from '../site-search/site-search.component';
import { FestiveLightsComponent } from '../../shared/components/festive/festive-lights.component';
import { FestiveService } from '../../core/services/festive.service';

@Component({
  selector: 'app-header',
  imports: [CommonModule, ToolbarModule, AvatarModule, ButtonModule, BadgeModule, RouterLink, NotificationDrawerComponent, BrandingComponent, SiteSearchComponent, FestiveLightsComponent],
  template: `
    <header class="header">
      <p-toolbar class="bg-surface-0 dark:bg-surface-900 border-none border-b border-surface-200 dark:border-surface-700 w-full mb-0 h-16 px-4 relative">
        <ng-template #start>
          <div class="flex items-center gap-2">
              <p-button icon="pi pi-bars" (onClick)="menuToggled.emit()" [text]="true" severity="secondary" styleClass="md:!hidden flex-shrink-0" />
              <app-branding [showVersion]="false" class="scale-[0.85] sm:scale-100 origin-left md:!hidden" />
          </div>
        </ng-template>

        <ng-template #end>
          <div class="flex items-center gap-4">
            @if (authService.isAuthenticated()) {
              @if (canSearch()) {
                <app-site-search />
              }
              <p-button 
                icon="pi pi-bell" 
                [text]="true" 
                [rounded]="true" 
                severity="secondary" 
                (onClick)="notificationDrawerService.open()"
                styleClass="!overflow-visible relative text-surface-600 dark:text-surface-400 hover:bg-surface-100 dark:hover:bg-surface-800 transition-colors">
                @if (notificationService.unreadCount() > 0) {
                  <p-badge 
                    [value]="notificationService.unreadCount() > 9 ? '9+' : notificationService.unreadCount()" 
                    severity="danger" 
                    class="absolute p-0 min-w-[18px] h-[18px] leading-[18px] text-[10px] -top-1 -right-1 flex items-center justify-center m-0" />
                }
              </p-button>

              <div 
                routerLink="/orders/saldo"
                class="flex items-center gap-2 bg-surface-100 dark:bg-surface-800 px-3 py-1.5 rounded-full border border-surface-200 dark:border-surface-700 cursor-pointer hover:bg-surface-200 dark:hover:bg-surface-700 transition-colors duration-200"
              >
                <i class="pi pi-wallet" [class]="saldoNegative() ? 'text-red-600 dark:text-red-400' : 'text-primary-500'"></i>
                <span class="font-semibold text-surface-900 dark:text-surface-0">{{ (authService.currentUser()?.saldo || 0) | currency:'EUR':'symbol' }}</span>
              </div>
            } @else {
              <p-button [label]="ls.t().login" icon="pi pi-sign-in" severity="primary" [routerLink]="['/login']" [queryParams]="{ returnUrl: router.url }" />
            }
          </div>
        </ng-template>
      </p-toolbar>
      @if (festive.christmas()) {
        <app-festive-lights />
      }

      <app-notification-drawer />
    </header>
  `,
  styles: `
    .header {
      width: 100%;
      position: relative;
    }
    ::ng-deep .p-toolbar {
      border-radius: 0 !important;
      border-top: none !important;
      border-left: none !important;
      border-right: none !important;
      padding: 0 1.5rem !important;
      height: 64px !important;
    }

  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HeaderComponent implements OnInit {
  authService = inject(AuthService);
  ls = inject(LanguageService);
  notificationService = inject(NotificationService);
  notificationDrawerService = inject(NotificationDrawerService);
  protected readonly festive = inject(FestiveService);
  public router = inject(Router);

  isSidebarOpen = input<boolean>(false);
  menuToggled = output<void>();

  /** A negative saldo shows the header's wallet in red. */
  saldoNegative = computed(() => (this.authService.currentUser()?.saldo ?? 0) < 0);

  /** The search API is for members and admins, not kiosk or guest accounts. */
  canSearch = computed(() => {
    const roles = this.authService.currentUser()?.roles ?? [];
    return roles.includes('User') || roles.includes('Admin');
  });



  ngOnInit() {
    if (this.authService.isAuthenticated()) {
      this.refreshUnreadCount();
    }

    this.router.events.pipe(
      filter(event => event instanceof NavigationEnd)
    ).subscribe(() => {
      this.notificationDrawerService.close();
      if (this.authService.isAuthenticated()) {
        this.refreshUnreadCount();
        this.authService.refreshCurrentUser();
      }
    });
  }

  /**
   * The badge is best effort: a failed count (API restarting or down, an expired session that the auth
   * interceptor already handles) keeps the last count instead of surfacing as an unhandled error.
   */
  private refreshUnreadCount(): void {
    this.notificationService.fetchUnreadCount().subscribe({
      error: (err: unknown) => console.warn('Failed to fetch the unread notification count:', err)
    });
  }
}
