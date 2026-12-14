import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MessageModule } from '@openng/optimus-ui/message';
import { ButtonModule } from '@openng/optimus-ui/button';
import { AuthService } from '../../../core/auth/auth.service';
import { LanguageService } from '../../../core/services/language.service';

/** Tells an admin without 2FA or a passkey that admin pages are blocked until they set one up. */
@Component({
  selector: 'app-second-factor-banner',
  imports: [RouterLink, MessageModule, ButtonModule],
  template: `
    @if (visible()) {
      <p-message severity="warn" styleClass="mb-4 w-full" role="alert">
        <div class="flex flex-col gap-2">
          <span class="font-semibold">{{ ls.t().second_factor_required_title }}</span>
          <span>{{ ls.t().second_factor_required_message }}</span>
          <div class="flex flex-wrap gap-2">
            <a pButton size="small" routerLink="/settings" [queryParams]="{ tab: 'security' }">
              <i class="pi pi-key" pButtonIcon></i>
              <span pButtonLabel>{{ ls.t().second_factor_setup_passkey }}</span>
            </a>
            <a pButton size="small" severity="secondary" [outlined]="true" routerLink="/settings" [queryParams]="{ tab: 'twofactor' }">
              <i class="pi pi-shield" pButtonIcon></i>
              <span pButtonLabel>{{ ls.t().second_factor_setup_2fa }}</span>
            </a>
          </div>
        </div>
      </p-message>
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class SecondFactorBannerComponent {
  private readonly auth = inject(AuthService);
  readonly ls = inject(LanguageService);
  readonly visible = computed(() => this.auth.currentUser()?.secondFactorRequired === true);
}
