import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, ElementRef, computed, effect, inject, signal, untracked, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { ButtonModule } from '@openng/optimus-ui/button';
import { EditorModule } from '@openng/optimus-ui/editor';
import { SkeletonModule } from '@openng/optimus-ui/skeleton';
import { AuthService } from '../../core/auth/auth.service';
import { AchievementEntry } from '../../core/models/achievement.model';
import { ApplicationUserDto } from '../../core/models/application-user.model';
import { UserStat } from '../../core/models/user-stat.model';
import { FeatureSwitchService } from '../../core/services/feature-switches';
import { LanguageService } from '../../core/services/language.service';
import { NotificationDrawerService } from '../../core/services/notification-drawer.service';
import { NotificationService } from '../../core/services/notification.service';
import { ProcessedContentPipe } from '../../shared/pipes/processed-content.pipe';
import { ResolveApiUrlPipe } from '../../shared/pipes/resolve-api-url.pipe';
import { AchievementService } from '../achievements/services/achievement.service';
import { OnboardingCardComponent } from '../onboarding/onboarding-card.component';
import { ApplicationUserService } from '../users/services/application-user.service';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../../environments/environment';

/**
 * Your own profile ("Profiel", a tab on phones), laid out like the app's Profiel tab: photo and name, a prominent
 * Meldingen card with the unread count (notifications have no tab of their own), the onboarding checklist, saldo and
 * stats, "Over mij", recent achievements, links to your orders, statistics and settings, and signing out.
 */
@Component({
  selector: 'app-profile',
  imports: [CurrencyPipe, FormsModule, RouterLink, ButtonModule, EditorModule, SkeletonModule, ProcessedContentPipe, ResolveApiUrlPipe, OnboardingCardComponent],
  template: `
    <div class="max-w-2xl mx-auto flex flex-col gap-4 pb-4">
      <h1 class="sr-only">{{ ls.t().profile }}</h1>

      <!-- Photo, name and user name; tap the photo to change it -->
      <section class="flex flex-col items-center gap-2 pt-2">
        <div class="relative">
          <button type="button" class="avatar w-28 h-28 rounded-full overflow-hidden flex items-center justify-center bg-surface-100 dark:bg-surface-800 border-4 border-primary cursor-pointer p-0"
            [attr.aria-label]="ls.t().change_picture" [disabled]="uploading()" (click)="fileInput.click()">
            @if (user()?.profilePictureUrl; as url) {
              <img [src]="url | resolveApiUrl" class="block w-full h-full rounded-full object-cover" [alt]="''" />
            } @else {
              <span class="text-4xl font-bold uppercase text-surface-500 dark:text-surface-400" aria-hidden="true">{{ initials() }}</span>
            }
            <span class="edit-badge absolute bottom-0 right-0 w-8 h-8 rounded-full flex items-center justify-center bg-primary text-primary-contrast" aria-hidden="true">
              <i class="pi pi-pencil text-sm"></i>
            </span>
          </button>
          <input #fileInput type="file" accept="image/jpeg,image/png,image/webp" class="hidden" (change)="onFile($event)" />
        </div>
        @if (user()?.profilePictureUrl) {
          <p-button [label]="ls.t().profile_remove_picture" icon="pi pi-trash" size="small" severity="secondary" [text]="true" (onClick)="deletePicture()" />
        }
        <p class="text-2xl font-bold m-0 text-center">{{ me()?.fullName }}</p>
        <p class="text-surface-500 m-0">&#64;{{ me()?.userName }}</p>
      </section>

      <!-- Meldingen: no tab of their own, so they sit at the top of your profile with the unread count -->
      <button type="button" class="row-card flex items-center gap-3 w-full text-left p-4 rounded-2xl border border-surface-200 dark:border-surface-700 bg-surface-0 dark:bg-surface-900 cursor-pointer"
        aria-haspopup="dialog" [attr.aria-label]="ls.t().tabbar_notifications + ', ' + notificationsSummary()" (click)="notificationDrawer.open()">
        <span class="w-11 h-11 rounded-xl flex items-center justify-center bg-primary-100 dark:bg-primary-900 text-primary-700 dark:text-primary-300" aria-hidden="true">
          <i class="pi pi-bell text-xl"></i>
        </span>
        <span class="flex-1 min-w-0 flex flex-col">
          <span class="font-bold">{{ ls.t().tabbar_notifications }}</span>
          <span class="text-surface-500 text-sm">{{ notificationsSummary() }}</span>
        </span>
        @if (unreadBadge(); as badge) {
          <span class="min-w-6 h-6 px-2 rounded-full bg-red-600 text-white text-xs font-bold flex items-center justify-center" aria-hidden="true">{{ badge }}</span>
        }
        <i class="pi pi-chevron-right text-surface-400" aria-hidden="true"></i>
      </button>

      <app-onboarding-card />

      <!-- Saldo and stats in one card -->
      <section class="grid grid-cols-3 rounded-2xl border border-surface-200 dark:border-surface-700 bg-surface-0 dark:bg-surface-900 py-4"
        [attr.aria-label]="ls.t().profile_numbers">
        <a routerLink="/orders/saldo" class="stat flex flex-col items-center gap-1 px-2 no-underline text-inherit">
          <span class="text-xl font-bold whitespace-nowrap" [class.negative]="saldoNegative()">{{ me()?.saldo ?? 0 | currency:'EUR':'symbol':'1.2-2':'nl-NL' }}</span>
          <span class="text-surface-500 text-sm">{{ ls.t().my_saldo }}</span>
        </a>
        <div class="stat flex flex-col items-center gap-1 px-2 border-x border-surface-200 dark:border-surface-700">
          <span class="text-xl font-bold">{{ stats()?.totalOrders ?? '–' }}</span>
          <span class="text-surface-500 text-sm">{{ ls.t().profile_total_orders }}</span>
        </div>
        <div class="stat flex flex-col items-center gap-1 px-2">
          <span class="text-xl font-bold">{{ stats()?.currentStreak ?? '–' }}</span>
          <span class="text-surface-500 text-sm">{{ ls.t().profile_streak }}</span>
        </div>
      </section>

      <!-- Over mij -->
      <section class="p-4 rounded-2xl border border-surface-200 dark:border-surface-700 bg-surface-0 dark:bg-surface-900 flex flex-col gap-3">
        <div class="flex items-center justify-between gap-2">
          <h2 class="text-lg font-bold m-0">{{ ls.t().profile_about_me }}</h2>
          @if (!editing()) {
            <p-button [label]="ls.t().edit" size="small" severity="secondary" [outlined]="true" (onClick)="startEdit()" />
          }
        </div>
        @if (editing()) {
          <p-editor [(ngModel)]="draft" [style]="{ height: '160px' }" [ariaLabel]="ls.t().profile_about_me" />
          <div class="flex gap-2 justify-end">
            <p-button [label]="ls.t().cancel" severity="secondary" [outlined]="true" (onClick)="editing.set(false)" />
            <p-button [label]="ls.t().save" [loading]="saving()" (onClick)="saveDescription()" />
          </div>
        } @else if (user()?.description; as description) {
          <div class="description" [innerHTML]="description | processedContent"></div>
        } @else {
          <p class="text-surface-500 m-0">{{ ls.t().profile_no_description }}</p>
        }
      </section>

      @if (features.isEnabled('achievements')) {
        <section class="flex flex-col gap-2">
          <h2 class="text-lg font-bold m-0">{{ ls.t().achievements }}</h2>
          @if (achievements().length) {
            <ul class="grid grid-cols-3 sm:grid-cols-4 gap-2 list-none m-0 p-0">
              @for (a of achievements(); track a.id) {
                <li>
                  <a [routerLink]="['/achievements', a.achievementId]" class="flex flex-col items-center gap-1 p-2 rounded-xl no-underline text-inherit hover:bg-surface-100 dark:hover:bg-surface-800">
                    <span class="w-16 h-16 rounded-2xl bg-surface-100 dark:bg-surface-800 flex items-center justify-center">
                      @if (a.imageUrl) {
                        <img [src]="a.imageUrl | resolveApiUrl" class="w-full h-full object-contain p-2" alt="" />
                      } @else {
                        <i class="pi pi-verified text-2xl text-primary" aria-hidden="true"></i>
                      }
                    </span>
                    <span class="text-xs text-center line-clamp-2">{{ a.achievementName }}</span>
                  </a>
                </li>
              }
            </ul>
          } @else {
            <p class="text-surface-500 m-0">{{ ls.t().profile_no_achievements }}</p>
          }
        </section>
      }

      <!-- Your orders, statistics, achievements and settings -->
      <nav class="rounded-2xl border border-surface-200 dark:border-surface-700 bg-surface-0 dark:bg-surface-900 overflow-hidden" [attr.aria-label]="ls.t().profile">
        @for (link of links(); track link.path) {
          <a [routerLink]="link.path" class="menu-row flex items-center gap-3 px-4 py-3 no-underline text-inherit hover:bg-surface-50 dark:hover:bg-surface-800">
            <i [class]="'pi ' + link.icon + ' text-primary text-lg'" aria-hidden="true"></i>
            <span class="flex-1">{{ link.label }}</span>
            <i class="pi pi-chevron-right text-surface-400" aria-hidden="true"></i>
          </a>
        }
      </nav>
      <button type="button" class="flex items-center gap-3 px-4 py-3 rounded-2xl border border-surface-200 dark:border-surface-700 bg-surface-0 dark:bg-surface-900 text-red-600 dark:text-red-400 cursor-pointer w-full text-left"
        (click)="auth.logout()">
        <i class="pi pi-sign-out text-lg" aria-hidden="true"></i><span class="font-medium">{{ ls.t().logout }}</span>
      </button>
    </div>
  `,
  styles: `
    /* visible so the edit badge can stick out; the picture rounds itself */
    .avatar { position: relative; overflow: visible; }
    .avatar:focus-visible, .row-card:focus-visible { outline: 2px solid var(--p-primary-500); outline-offset: 2px; }
    .edit-badge { border: 2px solid var(--p-surface-0); }
    :host-context(.dark) .edit-badge { border-color: var(--p-surface-900); }
    .negative { color: var(--p-red-600); }
    :host-context(.dark) .negative { color: var(--p-red-400); }
    .menu-row + .menu-row { border-top: 1px solid var(--p-surface-200); }
    :host-context(.dark) .menu-row + .menu-row { border-top-color: var(--p-surface-700); }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class ProfileComponent {
  protected readonly auth = inject(AuthService);
  protected readonly ls = inject(LanguageService);
  protected readonly features = inject(FeatureSwitchService);
  protected readonly notificationDrawer = inject(NotificationDrawerService);
  private readonly notifications = inject(NotificationService);
  private readonly http = inject(HttpClient);
  private readonly users = inject(ApplicationUserService);
  private readonly achievementService = inject(AchievementService);
  private readonly messages = inject(MessageService);
  private readonly confirmation = inject(ConfirmationService);
  private readonly fileInput = viewChild<ElementRef<HTMLInputElement>>('fileInput');

  protected readonly me = this.auth.currentUser;
  protected readonly user = signal<ApplicationUserDto | null>(null);
  protected readonly stats = signal<UserStat | null>(null);
  protected readonly achievements = signal<AchievementEntry[]>([]);
  protected readonly editing = signal(false);
  protected readonly saving = signal(false);
  protected readonly uploading = signal(false);
  protected draft = '';

  protected readonly initials = computed(() => (this.me()?.fullName ?? '?').substring(0, 1));
  protected readonly saldoNegative = computed(() => (this.me()?.saldo ?? 0) < 0);

  protected readonly unreadBadge = computed(() => {
    const count = this.notifications.unreadCount();
    return count > 9 ? '9+' : count > 0 ? String(count) : null;
  });

  protected readonly notificationsSummary = computed(() => {
    const count = this.notifications.unreadCount();
    if (count === 0) return this.ls.t().profile_notifications_none;
    return count === 1 ? this.ls.t().profile_notifications_one : this.ls.translate('profile_notifications_many', { count });
  });

  protected readonly links = computed(() => [
    ...(this.features.isEnabled('achievements') ? [{ path: '/achievements', icon: 'pi-verified', label: this.ls.t().achievements }] : []),
    { path: '/orders/personal', icon: 'pi-history', label: this.ls.t().my_orders },
    { path: '/stats', icon: 'pi-chart-line', label: this.ls.t().profile_stats },
    { path: '/settings', icon: 'pi-cog', label: this.ls.t().user_settings },
  ]);

  constructor() {
    effect(() => {
      const id = this.me()?.id;
      if (id) untracked(() => this.load(id));
    });
  }

  private load(id: string): void {
    this.http.get<ApplicationUserDto>(`${environment.apiUrl}/api/v1/ApplicationUser/${id}/profile`).subscribe({
      next: user => this.user.set(user),
      error: () => this.user.set(null),
    });
    this.users.getUserStats(id).subscribe({ next: s => this.stats.set(s), error: () => this.stats.set(null) });
    if (this.features.isEnabled('achievements')) {
      this.achievementService.getAchievementEntries(id).subscribe({
        next: entries => this.achievements.set(
          [...entries].sort((a, b) => new Date(b.dateAdded).getTime() - new Date(a.dateAdded).getTime()).slice(0, 8)),
        error: () => this.achievements.set([]),
      });
    }
  }

  protected startEdit(): void {
    this.draft = this.user()?.description ?? '';
    this.editing.set(true);
  }

  protected saveDescription(): void {
    this.saving.set(true);
    const description = this.draft;
    this.auth.updateMe({ description }).subscribe({
      next: () => {
        this.saving.set(false);
        this.editing.set(false);
        const user = this.user();
        if (user) this.user.set({ ...user, description });
      },
      error: () => {
        this.saving.set(false);
        this.messages.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().profile_save_failed });
      },
    });
  }

  protected onFile(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) return;
    this.uploading.set(true);
    this.auth.uploadProfilePicture('', file).subscribe({
      next: () => this.afterPictureChange(),
      error: () => {
        this.uploading.set(false);
        this.messages.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().profile_picture_failed });
      },
    });
  }

  protected deletePicture(): void {
    this.confirmation.confirm({
      header: this.ls.t().profile_remove_picture,
      message: this.ls.t().profile_remove_picture_confirm,
      icon: 'pi pi-exclamation-triangle',
      accept: () => this.auth.deleteProfilePicture().subscribe({
        next: () => this.afterPictureChange(),
        error: () => this.messages.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().profile_picture_failed }),
      }),
    });
  }

  private afterPictureChange(): void {
    this.uploading.set(false);
    const input = this.fileInput()?.nativeElement;
    if (input) input.value = '';
    const id = this.me()?.id;
    if (id) this.load(id);
    this.auth.reloadCurrentUser().subscribe({ error: () => undefined });
  }
}
