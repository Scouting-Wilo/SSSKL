import { Component, ChangeDetectionStrategy, inject, signal, effect, HostListener, ElementRef } from '@angular/core';
import { trigger, transition, style, animate, group } from '@angular/animations';
import { CommonModule } from '@angular/common';
import { TooltipModule } from '@openng/optimus-ui/tooltip';
import { DrawerModule } from '@openng/optimus-ui/drawer';
import { ButtonModule } from '@openng/optimus-ui/button';
import { ProgressSpinnerModule } from '@openng/optimus-ui/progressspinner';
import { Router } from '@angular/router';
import { NotificationService } from '../../../core/services/notification.service';
import { LanguageService } from '../../../core/services/language.service';
import { NotificationDrawerService } from '../../../core/services/notification-drawer.service';
import { NotificationDto } from '../../../core/models/notification.model';
import { finalize } from 'rxjs';
import { FriendlyDatePipe } from '../../pipes/friendly-date.pipe';
import { LoadErrorComponent } from '../load-error/load-error.component';

@Component({
  selector: 'app-notification-drawer',
  standalone: true,
  imports: [CommonModule, DrawerModule, ButtonModule, ProgressSpinnerModule, TooltipModule, FriendlyDatePipe, LoadErrorComponent],
  animations: [
    trigger('notificationItem', [
      transition(':leave', [
        style({ overflow: 'hidden' }),
        group([
          animate('300ms cubic-bezier(0.4, 0, 0.2, 1)', style({ transform: 'translateX(100%)', opacity: 0 })),
          animate('300ms 100ms ease-out', style({ height: 0, marginBottom: 0, marginTop: 0, paddingTop: 0, paddingBottom: 0 }))
        ])
      ])
    ])
  ],
  template: `
    <p-drawer [visible]="drawerService.drawerVisible()"
              (visibleChange)="onVisibleChange($event)"
              position="top" 
              [showCloseIcon]="true" 
              [modal]="false"
              [blockScroll]="false"
              [appendTo]="'body'"
              styleClass="notification-drawer !h-auto w-full flex flex-col bg-surface-0 dark:bg-surface-900 border-none rounded-b-2xl shadow-xl max-h-[90vh]">
      <ng-template #header>
        <div class="flex items-center justify-between w-full pr-2">
          <h2 class="text-xl font-bold m-0 text-surface-900 dark:text-surface-0">{{ ls.t().notifications_title }}</h2>
          @if (notifications().length > 0) {
            <p-button [label]="ls.t().notifications_mark_all_read" [text]="true" size="small" (onClick)="markAllAsRead()" [loading]="markingAll()" styleClass="text-sm px-2 py-1" />
          }
        </div>
      </ng-template>

      <div class="px-2 pb-2">
        @if (loading()) {
          <div class="flex justify-center p-8">
            <p-progress-spinner class="w-8 h-8" />
          </div>
        } @else if (loadError()) {
          <app-load-error (retry)="loadNotifications()" />
        } @else if (notifications().length === 0) {
           <div class="flex flex-col items-center justify-center p-8 text-surface-500">
             <i class="pi pi-bell-slash text-4xl mb-4" aria-hidden="true"></i>
             <p>{{ ls.t().notifications_none_new }}</p>
           </div>
        } @else {
          <ul class="list-none m-0 p-0 flex flex-col gap-2">
            @for (notification of notifications(); track notification.id) {
              <li [@notificationItem]
                   class="flex items-center gap-2 rounded-xl hover:bg-surface-100 dark:hover:bg-surface-800 transition-colors border border-transparent hover:border-surface-200 dark:hover:border-surface-700">
                 <!-- The row's text is a real button (Tab, Enter); "mark as read" is a second button beside it, not inside. -->
                 <button type="button" class="drawer-row flex-1 min-w-0 flex items-center gap-4 p-4 text-left cursor-pointer rounded-xl"
                   (click)="onNotificationClick(notification)">
                   <span class="bg-primary-100 dark:bg-primary-900/30 w-11 h-11 flex items-center justify-center rounded-full text-primary-600 dark:text-primary-400 flex-shrink-0" aria-hidden="true">
                      <i class="pi pi-bell text-lg"></i>
                   </span>
                   <span class="flex-1 min-w-0">
                      <span class="block font-bold text-surface-900 dark:text-surface-0 truncate text-base leading-tight">{{ notification.title }}</span>
                      <span class="block mt-0.5 text-sm text-surface-600 dark:text-surface-400 line-clamp-2 leading-snug">{{ notification.message }}</span>
                   </span>
                   <span class="text-xs font-medium text-surface-500 whitespace-nowrap">{{ notification.createdOn | friendlyDate }}</span>
                 </button>
                 <p-button icon="pi pi-check" [rounded]="true" [outlined]="true" size="small" class="mr-3 flex-shrink-0"
                   (onClick)="markAsRead(notification)"
                   [ariaLabel]="ls.t().notifications_mark_read + ': ' + notification.title" [pTooltip]="ls.t().notifications_mark_read" styleClass="w-8 h-8" />
              </li>
            }
          </ul>
        }

        <div class="mt-4">
          @if (notificationService.unreadCount() > notifications().length) {
            <p-button 
              [label]="ls.translate('notifications_view_all_unread', { count: notificationService.unreadCount() })" 
              severity="primary" 
              styleClass="w-full"
              (onClick)="viewAll()" />
          } @else {
            <p-button 
              [label]="ls.t().notifications_view_older" 
              [outlined]="true" 
              styleClass="w-full"
              (onClick)="viewAll()" />
          }
        </div>
      </div>
    </p-drawer>
  `,
  styles: `
    .drawer-row:focus-visible { outline: 2px solid var(--p-primary-500); outline-offset: -2px; }
    ::ng-deep .notification-drawer {
      height: auto !important;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotificationDrawerComponent {
  public notificationService = inject(NotificationService);
  public drawerService = inject(NotificationDrawerService);
  public ls = inject(LanguageService);
  private router = inject(Router);
  private elementRef = inject(ElementRef);

  notifications = signal<NotificationDto[]>([]);
  loading = signal(false);
  loadError = signal(false);
  markingAll = signal(false);

  constructor() {
    effect(() => {
      if (this.drawerService.drawerVisible()) {
        this.loadNotifications();
      }
    });
  }

  @HostListener('document:mousedown', ['$event'])
  onDocumentClick(event: MouseEvent) {
    if (!this.drawerService.drawerVisible()) return;

    const target = event.target as HTMLElement;
    
    // Check if click is inside the drawer (which is appended to body)
    const isInsideDrawer = !!target.closest('.notification-drawer');
    
    // Check if click is on the bell button in the header (to avoid immediate close/open toggle)
    // We target the button via its class or close association in app-header
    const isBellButton = !!target.closest('app-header');

    if (!isInsideDrawer && !isBellButton) {
      this.drawerService.close();
    }
  }

  onVisibleChange(visible: boolean) {
    if (!visible) {
      this.drawerService.close();
    }
  }

  loadNotifications() {
    this.loading.set(true);
    this.notificationService.getNotifications(true, 0, 6).pipe(
      finalize(() => this.loading.set(false))
    ).subscribe({
      next: data => {
        this.notifications.set(data);
        this.loadError.set(false);
      },
      error: () => {
        this.notifications.set([]);
        this.loadError.set(true);
      },
    });
  }

  markAsRead(notification: NotificationDto) {
    this.notificationService.markAsRead(notification.id).subscribe(() => {
      this.notifications.update(list => list.filter(n => n.id !== notification.id));
    });
  }

  markAllAsRead() {
    this.markingAll.set(true);
    this.notificationService.markAllAsRead().pipe(
      finalize(() => this.markingAll.set(false))
    ).subscribe(() => {
      this.notifications.set([]);
    });
  }

  onNotificationClick(notification: NotificationDto) {
    this.markAsRead(notification);
    const linkUri = notification.linkUri;
    if (linkUri) {
      this.drawerService.close();
      void this.router.navigateByUrl(linkUri);
    }
  }

  viewAll() {
    this.drawerService.close();
    void this.router.navigate(['/notifications']);
  }
}
