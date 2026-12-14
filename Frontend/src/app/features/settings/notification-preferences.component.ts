import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MessageService } from '@openng/optimus-ui/api';
import { ToggleSwitchModule } from '@openng/optimus-ui/toggleswitch';
import { LanguageService } from '../../core/services/language.service';
import {
  NotificationPreference,
  NotificationPreferencesService,
  NotificationType,
} from '../../core/services/notification-preferences.service';

/** Push on/off per notification type. The choices apply to web push and the mobile app. */
@Component({
  selector: 'app-notification-preferences',
  imports: [FormsModule, ToggleSwitchModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="p-4 bg-surface-50 dark:bg-surface-800/50 rounded-lg border border-surface-200 dark:border-surface-700">
      <h3 class="text-xl font-semibold mb-2 flex items-center gap-2">
        <i class="pi pi-sliders-h text-primary" aria-hidden="true"></i>
        {{ ls.t().notification_types }}
      </h3>
      <p class="text-sm text-surface-500 mb-4">{{ ls.t().notification_types_desc }}</p>

      @if (loadFailed()) {
        <p class="text-sm text-orange-500" role="alert">{{ ls.t().notification_types_load_failed }}</p>
      } @else if (preferences() === null) {
        <div class="flex justify-center p-2">
          <i class="pi pi-spin pi-spinner text-xl text-surface-500" aria-hidden="true"></i>
          <span class="sr-only">{{ ls.t().loading }}</span>
        </div>
      } @else {
        <ul class="flex flex-col divide-y divide-surface-200 dark:divide-surface-700">
          @for (pref of preferences(); track pref.type) {
            <li class="flex items-center justify-between gap-4 py-3">
              <div class="flex flex-col gap-1 min-w-0 flex-1">
                <label [for]="'push-' + pref.type" class="font-medium cursor-pointer">{{ label(pref.type) }}</label>
                <span [id]="'push-desc-' + pref.type" class="text-sm text-surface-500 leading-tight">{{ description(pref.type) }}</span>
              </div>
              <p-toggleswitch
                [inputId]="'push-' + pref.type"
                [ariaLabelledBy]="'push-desc-' + pref.type"
                [ngModel]="pref.pushEnabled"
                (ngModelChange)="toggle(pref.type, $event)"
                [disabled]="saving() === pref.type">
              </p-toggleswitch>
            </li>
          }
        </ul>
      }
    </div>
  `,
})
export class NotificationPreferencesComponent {
  protected readonly ls = inject(LanguageService);
  private readonly service = inject(NotificationPreferencesService);
  private readonly messages = inject(MessageService);

  protected readonly preferences = signal<NotificationPreference[] | null>(null);
  protected readonly loadFailed = signal(false);
  /** The type being saved; its switch is disabled meanwhile. */
  protected readonly saving = signal<NotificationType | null>(null);

  constructor() {
    this.service.get().subscribe({
      next: prefs => this.preferences.set(prefs),
      error: () => this.loadFailed.set(true),
    });
  }

  protected label(type: NotificationType): string {
    return this.ls.translate(`notification_type_${type}` as const);
  }

  protected description(type: NotificationType): string {
    return this.ls.translate(`notification_type_${type}_desc` as const);
  }

  protected toggle(type: NotificationType, pushEnabled: boolean): void {
    const previous = this.preferences();
    this.preferences.update(list => list?.map(p => (p.type === type ? { ...p, pushEnabled } : p)) ?? list);
    this.saving.set(type);
    this.service.update([{ type, pushEnabled }]).subscribe({
      next: prefs => {
        this.preferences.set(prefs);
        this.saving.set(null);
      },
      error: () => {
        this.preferences.set(previous);
        this.saving.set(null);
        this.messages.add({
          severity: 'error',
          summary: this.ls.t().error,
          detail: this.ls.t().notification_types_save_failed,
        });
      },
    });
  }
}
