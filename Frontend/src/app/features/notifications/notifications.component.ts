import { Component, ChangeDetectionStrategy, inject, signal, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { NotificationService } from '../../core/services/notification.service';
import { LanguageService } from '../../core/services/language.service';
import { NotificationDto } from '../../core/models/notification.model';
import { ButtonModule } from '@openng/optimus-ui/button';
import { ProgressSpinnerModule } from '@openng/optimus-ui/progressspinner';
import { Router } from '@angular/router';
import { FriendlyDatePipe } from '../../shared/pipes/friendly-date.pipe';
import { LoadErrorComponent } from '../../shared/components/load-error/load-error.component';

@Component({
  selector: 'app-notifications',
  standalone: true,
  imports: [FriendlyDatePipe, CommonModule, ButtonModule, ProgressSpinnerModule, LoadErrorComponent],
  template: `
    <div class="max-w-4xl mx-auto py-8 px-4">
      <div class="flex justify-between items-center mb-8">
         <div>
            <h1 class="text-3xl font-black tracking-tight text-surface-900 dark:text-surface-0 m-0">{{ ls.t().notifications_title }}</h1>
            <p class="text-surface-500 mt-2 m-0">{{ ls.t().notifications_desc }}</p>
         </div>
         @if (notificationService.unreadCount() > 0) {
            <p-button [label]="ls.t().notifications_mark_all_read" icon="pi pi-check-circle" size="small" (onClick)="markAllAsRead()" [loading]="markingAll()" />
         }
      </div>

      @if (loadError()) {
        <app-load-error [retrying]="loading()" (retry)="loadNotifications()" />
      } @else {
        <div class="bg-surface-0 dark:bg-surface-900 rounded-3xl shadow-sm border border-surface-200 dark:border-surface-800 overflow-hidden">
          @if (loading() && notifications().length === 0) {
            <div class="flex justify-center p-12">
              <p-progress-spinner class="w-10 h-10" />
            </div>
          } @else if (notifications().length === 0) {
             <div class="flex flex-col items-center justify-center p-16 text-surface-500">
               <i class="pi pi-bell-slash text-6xl mb-6 text-surface-300 dark:text-surface-600" aria-hidden="true"></i>
               <h2 class="text-xl font-bold m-0 text-surface-900 dark:text-surface-0">{{ ls.t().notifications_empty }}</h2>
               <p class="mt-2">{{ ls.t().notifications_empty_desc }}</p>
             </div>
          } @else {
            <ul class="list-none m-0 p-0 flex flex-col divide-y divide-surface-100 dark:divide-surface-800">
              @for (notification of notifications(); track notification.id) {
                <li>
                  <!-- A real button, so the row is reachable with Tab and announced as unread or read. -->
                  <button type="button"
                     class="notification-row w-full text-left flex items-start gap-4 p-6 transition-colors hover:bg-surface-50 dark:hover:bg-surface-800/50 cursor-pointer"
                     [class]="notification.isRead ? '' : 'bg-primary-50 dark:bg-primary-900/10'"
                     [attr.aria-label]="(notification.isRead ? '' : ls.t().notifications_unread_prefix + ' ') + notification.title + ', ' + (notification.createdOn | friendlyDate)"
                     (click)="onNotificationClick(notification)">
                   <span class="w-12 h-12 flex items-center justify-center rounded-full flex-shrink-0"
                     [class]="notification.isRead ? 'bg-surface-100 dark:bg-surface-800 text-surface-500' : 'bg-primary-100 dark:bg-primary-900/30 text-primary-600 dark:text-primary-400'"
                     aria-hidden="true">
                      <i class="pi text-xl" [class.pi-envelope]="notification.isRead" [class.pi-bell]="!notification.isRead"></i>
                   </span>
                   <span class="flex-1 min-w-0" aria-hidden="true">
                      <span class="flex justify-between items-start gap-4 mb-1">
                          <span class="font-bold" [class]="notification.isRead ? 'text-surface-700 dark:text-surface-300' : 'text-surface-900 dark:text-surface-0'">
                            {{ notification.title }}
                          </span>
                          <span class="text-sm font-medium text-surface-500 whitespace-nowrap">{{ notification.createdOn | friendlyDate }}</span>
                      </span>
                      <span class="block text-surface-600 dark:text-surface-400 leading-relaxed">{{ notification.message }}</span>
                   </span>
                  </button>
                </li>
              }
            </ul>
          }
        </div>
        @if (skip() > 0 || notifications().length >= pageSize) {
          <div class="flex justify-between mt-4">
              <p-button icon="pi pi-arrow-left" [label]="ls.t().notifications_newer" [disabled]="skip() === 0" (onClick)="prevPage()" [text]="true" />
              <p-button icon="pi pi-arrow-right" [label]="ls.t().notifications_older" iconPos="right" [disabled]="notifications().length < pageSize" (onClick)="nextPage()" [text]="true" />
          </div>
        }
      }
    </div>
  `,
  styles: `
    .notification-row:focus-visible { outline: 2px solid var(--p-primary-500); outline-offset: -2px; }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotificationsComponent implements OnInit {
  notificationService = inject(NotificationService);
  ls = inject(LanguageService);
  private router = inject(Router);

  notifications = signal<NotificationDto[]>([]);
  loading = signal(false);
  /** The last load failed: the page shows an error with a retry instead of "no notifications". */
  loadError = signal(false);
  markingAll = signal(false);

  skip = signal(0);
  pageSize = 20;

  ngOnInit() {
    this.loadNotifications();
  }

  loadNotifications() {
    this.loading.set(true);
    // unreadOnly is false, because we want to see all
    this.notificationService.getNotifications(false, this.skip(), this.pageSize).subscribe({
      next: (data) => {
        this.notifications.set(data);
        this.loadError.set(false);
        this.loading.set(false);
      },
      error: () => {
        this.notifications.set([]);
        this.loadError.set(true);
        this.loading.set(false);
      }
    });
  }

  nextPage() {
    this.skip.update(s => s + this.pageSize);
    this.loadNotifications();
  }

  prevPage() {
    if (this.skip() > 0) {
      this.skip.update(s => s - this.pageSize);
      this.loadNotifications();
    }
  }

  onNotificationClick(notification: NotificationDto) {
    if (!notification.isRead) {
      this.notificationService.markAsRead(notification.id).subscribe(() => {
        this.notifications.update(list => list.map(n => n.id === notification.id ? { ...n, isRead: true } : n));
      });
    }

    if (notification.linkUri) {
      void this.router.navigateByUrl(notification.linkUri);
    }
  }

  markAllAsRead() {
    this.markingAll.set(true);
    this.notificationService.markAllAsRead().subscribe({
      next: () => {
        this.notifications.update(list => list.map(n => ({ ...n, isRead: true })));
        this.markingAll.set(false);
      },
      error: () => this.markingAll.set(false)
    });
  }
}
