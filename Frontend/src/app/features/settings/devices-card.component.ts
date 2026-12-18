import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { ButtonModule } from '@openng/optimus-ui/button';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { DevicesService, UserDevice } from '../../core/services/devices.service';
import { AuthService } from '../../core/auth/auth.service';
import { LanguageService } from '../../core/services/language.service';
import { FriendlyDatePipe } from '../../shared/pipes/friendly-date.pipe';

/** The devices that get the user's notifications, and "sign out everywhere". Part of the security tab. */
@Component({
  selector: 'app-devices-card',
  imports: [FriendlyDatePipe, ButtonModule],
  template: `
    <div class="p-4 bg-surface-50 dark:bg-surface-800/50 rounded-lg border border-surface-200 dark:border-surface-700">
      <h3 class="text-xl font-semibold mb-4 flex items-center gap-2">
        <i class="pi pi-mobile text-primary"></i>
        {{ ls.t().devices_title }}
      </h3>
      <p class="text-sm text-surface-500 mb-4">{{ ls.t().devices_description }}</p>

      <div class="flex flex-col gap-3 mb-6">
        @for (device of devices(); track device.id) {
          <div class="flex items-center justify-between p-3 bg-surface-0 dark:bg-surface-900 rounded border border-surface-200 dark:border-surface-700">
            <div class="flex items-center gap-3">
              <i class="pi text-xl text-surface-500" [class]="device.kind === 'App' ? 'pi-mobile' : 'pi-globe'" aria-hidden="true"></i>
              <div class="flex flex-col gap-1">
                <span class="font-medium">{{ label(device) }}</span>
                <span class="text-xs text-surface-500">{{ ls.t().devices_last_seen }} {{ device.lastSeenOn | friendlyDate }}</span>
              </div>
            </div>
            <p-button icon="pi pi-trash" severity="danger" [text]="true" [ariaLabel]="ls.t().devices_remove"
              [loading]="removingId() === device.id" (onClick)="remove(device)"></p-button>
          </div>
        } @empty {
          @if (!loading()) {
            <div class="text-center py-4 text-surface-500 italic">{{ ls.t().devices_none }}</div>
          }
        }
      </div>

      <h4 class="text-lg font-semibold mb-2">{{ ls.t().sign_out_everywhere }}</h4>
      <p class="text-sm text-surface-500 mb-4">{{ ls.t().sign_out_everywhere_description }}</p>
      <p-button [label]="ls.t().sign_out_everywhere" icon="pi pi-sign-out" severity="danger" [outlined]="true"
        [loading]="signingOut()" (onClick)="confirmSignOutEverywhere()"></p-button>
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class DevicesCardComponent implements OnInit {
  private readonly devicesService = inject(DevicesService);
  private readonly authService = inject(AuthService);
  private readonly messageService = inject(MessageService);
  private readonly confirmationService = inject(ConfirmationService);
  readonly ls = inject(LanguageService);

  readonly devices = signal<UserDevice[]>([]);
  readonly loading = signal(true);
  readonly removingId = signal<string | null>(null);
  readonly signingOut = signal(false);

  ngOnInit(): void {
    this.load();
  }

  label(device: UserDevice): string {
    return device.kind === 'App'
      ? `${this.ls.t().devices_app} (${device.platform})`
      : `${device.platform} (${this.ls.t().devices_browser})`;
  }

  remove(device: UserDevice): void {
    this.removingId.set(device.id);
    this.devicesService.removeDevice(device.id).subscribe({
      next: () => {
        this.removingId.set(null);
        this.devices.update(list => list.filter(d => d.id !== device.id));
      },
      error: () => {
        this.removingId.set(null);
        this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().delete_failed });
      }
    });
  }

  confirmSignOutEverywhere(): void {
    this.confirmationService.confirm({
      header: this.ls.t().sign_out_everywhere,
      message: this.ls.t().sign_out_everywhere_confirm,
      icon: 'pi pi-exclamation-triangle',
      acceptButtonStyleClass: 'p-button-danger',
      rejectButtonStyleClass: 'p-button-secondary p-button-text',
      accept: () => this.signOutEverywhere()
    });
  }

  private signOutEverywhere(): void {
    this.signingOut.set(true);
    this.devicesService.signOutEverywhere().subscribe({
      next: () => {
        this.signingOut.set(false);
        this.messageService.add({ severity: 'success', summary: this.ls.t().success, detail: this.ls.t().sign_out_everywhere_done });
        this.authService.logout();
      },
      error: () => {
        this.signingOut.set(false);
        this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().sign_out_everywhere_failed });
      }
    });
  }

  private load(): void {
    this.devicesService.getDevices().subscribe({
      next: devices => {
        this.devices.set(devices);
        this.loading.set(false);
      },
      error: () => this.loading.set(false)
    });
  }
}
