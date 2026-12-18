import { Component, ChangeDetectionStrategy, inject, input } from '@angular/core';
import { Router } from '@angular/router';
import { TagModule } from '@openng/optimus-ui/tag';
import { AuthService } from '../../../core/auth/auth.service';
import { AppVersionService } from '../../../core/services/app-version.service';
import { FestiveService } from '../../../core/services/festive.service';

@Component({
  selector: 'app-branding',
  imports: [TagModule],
  template: `
    <div 
      class="flex items-center justify-center"
      [class.cursor-pointer]="authService.isAuthenticated()"
      (click)="onClick()"
      (keydown.enter)="onClick()"
      (keydown.space)="onClick()"
      [attr.role]="authService.isAuthenticated() ? 'button' : null"
      [attr.tabindex]="authService.isAuthenticated() ? 0 : null"
    >
      <h2 class="text-xl font-bold m-0 relative">
        @if (festive.christmas()) {
          <!-- A Santa hat on the first S: decoration, so hidden from screen readers. -->
          <svg class="santa-hat" viewBox="0 0 32 28" width="26" height="23" aria-hidden="true" focusable="false">
            <path d="M5 21 C7 10 14 3 22 4 C26 5 28 9 29 15 L25 14 C24 11 22 9 20 10 C17 12 15 17 14 21 Z" fill="#dc2626" />
            <path d="M3 20 Q15 17 17 21 L16 26 Q9 23 3 25 Z" fill="#f8fafc" stroke="#cbd5e1" stroke-width="0.75" />
            <circle cx="27.5" cy="17" r="3.5" fill="#f8fafc" stroke="#cbd5e1" stroke-width="0.75" />
          </svg>
        }
        SSSKL
      </h2>
      @if (showVersion()) {
        <p-tag class="ml-2" [value]="'v' + versionService.version()" />
      }
    </div>
  `,
  styles: `
    :host {
      display: block;
    }
    .santa-hat {
      position: absolute;
      left: -11px;
      top: -15px;
      transform: rotate(-18deg);
      pointer-events: none;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class BrandingComponent {
  authService = inject(AuthService);
  versionService = inject(AppVersionService);
  protected readonly festive = inject(FestiveService);
  private router = inject(Router);

  showVersion = input<boolean>(true);

  onClick() {
    if (this.authService.isAuthenticated()) {
      void this.router.navigate(['/pos']);
    }
  }
}
