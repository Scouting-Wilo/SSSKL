import { Component, inject, signal, ChangeDetectionStrategy, viewChild, afterNextRender, DestroyRef } from '@angular/core';
import { Subscription } from 'rxjs';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterModule, ActivatedRoute } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { WebAuthnService } from './services/webauthn.service';
import { LanguageService } from '../../core/services/language.service';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { PasswordModule } from '@openng/optimus-ui/password';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { MessageModule } from '@openng/optimus-ui/message';
import { CheckboxModule } from '@openng/optimus-ui/checkbox';
import { BrandingComponent } from '../../shared/components/branding/branding.component';
import { TurnstileComponent } from '../../shared/components/turnstile/turnstile.component';
import { TurnstileService, isTurnstileFailure } from '../../core/services/turnstile.service';
import { EmbeddedService } from '../../core/services/embedded.service';
import { FestiveService } from '../../core/services/festive.service';
import { ThemeService } from '../../core/services/theme.service';
import { SnowfallComponent } from '../../shared/components/festive/snowfall.component';

/** Passkey autofill gives up after this many failed sign-ins in a row (e.g. offline), until the next attempt. */
const MAX_AUTOFILL_FAILURES = 3;

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    InputTextModule,
    PasswordModule,
    ButtonModule,
    CardModule,
    MessageModule,
    CheckboxModule,
    RouterModule,
    BrandingComponent,
    TurnstileComponent,
    SnowfallComponent
  ],
  template: `
    <div class="login-wrapper">
      @if (festive.christmas()) {
        <app-snowfall class="absolute inset-0" [color]="theme.isDark() ? '255, 255, 255' : '148, 163, 184'" />
      }
      <p-card class="login-card">
        <ng-template #header>
          <div class="flex items-center justify-between p-5 pb-0">
            <div class="flex items-center">
              <app-branding />
            </div>
            <p-button icon="pi pi-arrow-left" [label]="lang.t().back" [text]="true" routerLink="/" severity="secondary" size="small"></p-button>
          </div>
        </ng-template>

        <div class="mb-5">
          <h3 class="text-xl font-medium mt-0 mb-3 text-surface-900 dark:text-surface-0">{{ lang.t().login }}</h3>  
          <p class="text-surface-500 m-0">{{ lang.t().dont_have_account }} <a routerLink="/register" class="text-primary hover:underline cursor-pointer">{{ lang.t().register }}</a></p>
        </div>

        <form [formGroup]="loginForm" (ngSubmit)="onSubmit()">
          
          @if (!requires2FA()) {
            <div class="field">
              <label for="userName" class="block">{{ lang.t().username }}</label>
              <input 
                id="userName" 
                autocomplete="username webauthn"
                type="text" 
                pInputText 
                formControlName="userName" 
                class="w-full"
              />
              @if (loginForm.controls['userName'].invalid && loginForm.controls['userName'].touched) {
                 <small class="p-error block mt-1">{{ lang.t().username_required }}</small>
              }
            </div>


          <div class="field mt-4">
            <label for="password" class="block">{{ lang.t().password }}</label>
            <p-password 
              id="password" 
              formControlName="password" 
              [feedback]="false" 
              [toggleMask]="true"
              class="w-full"
              inputStyleClass="w-full"
            ></p-password>
            @if (loginForm.controls['password'].invalid && loginForm.controls['password'].touched) {
               <small class="p-error block mt-1">{{ lang.t().password_required }}</small>
            }
          </div>

          <div class="field-checkbox mt-4 flex items-center">
            <p-checkbox formControlName="rememberMe" [binary]="true" inputId="rememberMe"></p-checkbox>
            <label for="rememberMe" class="ml-2 font-medium text-surface-900 dark:text-surface-0 cursor-pointer">{{ lang.t().remember_me }}</label>
          </div>
          <div class="mt-3">
            <a routerLink="/forgot-password" class="text-primary hover:underline cursor-pointer">Wachtwoord vergeten?</a>
          </div>
          } @else {
            <div class="field">
              <label for="twoFactorCode" class="block">{{ lang.t().tfa_code }}</label>
              <input 
                id="twoFactorCode" 
                type="text" 
                pInputText 
                formControlName="twoFactorCode" 
                placeholder="6-digit code"
                class="w-full text-lg tracking-[0.2em] font-mono text-center"
                maxlength="6"
              />
              <small class="text-surface-500 block mt-2 text-center">{{ lang.t().tfa_help }}</small>
            </div>
          }

          <app-turnstile action="login" (tokenChange)="turnstileToken.set($event)" />

          @if (errorMessage()) {
             <p-message severity="error" class="w-full mt-4">{{ errorMessage() }}</p-message>
          }

          <div class="mt-4 flex gap-2">
            <p-button 
              [label]="lang.t().login" 
              type="submit" 
              [disabled]="loginForm.invalid || isLoading() || turnstile.blocksSubmit(turnstileToken())" 
              [loading]="isLoading()"
              styleClass="flex-1">
            </p-button>
            <p-button 
              icon="pi pi-key" 
              [label]="lang.t().passkey" 
              type="button"
              (onClick)="onPasskeyLogin()"
              [disabled]="isLoading()" 
              [loading]="isLoading()"
              styleClass="flex-1"
              severity="secondary">
            </p-button>
          </div>
        </form>
      </p-card>
    </div>
  `,
  styles: [`
    .login-wrapper {
      display: flex;
      justify-content: center;
      align-items: center;
      height: 100vh;
      background-color: var(--surface-ground);
      position: relative;
      overflow: hidden;
    }
    .login-card {
      width: 100%;
      max-width: 400px;
      position: relative;
      z-index: 1;
    }
    .field {
      margin-bottom: 1.5rem;
    }
    .block {
      display: block;
    }
    .w-full {
      width: 100%;
    }
    .mt-4 {
      margin-top: 1rem;
    }
    .mt-3 {
      margin-top: 0.75rem;
    }
    .mt-1 {
      margin-top: 0.25rem;
    }
    ::ng-deep .p-checkbox .p-checkbox-box {
      border-radius: 4px;
    }
  `],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export default class LoginComponent {
  private fb = inject(FormBuilder);
  private authService = inject(AuthService);
  private webAuthnService = inject(WebAuthnService);
  public readonly lang = inject(LanguageService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  loginForm = this.fb.group({
    userName: ['', Validators.required],
    password: ['', Validators.required],
    rememberMe: [false],
    twoFactorCode: ['']
  });

  isLoading = signal(false);
  errorMessage = signal('');
  requires2FA = signal(false);

  protected readonly turnstile = inject(TurnstileService);
  protected readonly turnstileToken = signal<string | null>(null);
  private readonly turnstileWidget = viewChild(TurnstileComponent);
  private readonly embedded = inject(EmbeddedService);
  protected readonly festive = inject(FestiveService);
  protected readonly theme = inject(ThemeService);

  // Passkey autofill: a pending conditional passkey request, so the browser offers passkeys in the user name
  // field's autofill. Only one passkey request can be pending, so it's stopped before every other login.
  private autofill: { controller: AbortController; subscription: Subscription } | null = null;
  private autofillFailures = 0;

  constructor() {
    // After the first render: the browser attaches the passkeys to the field with autocomplete="... webauthn".
    afterNextRender(() => void this.startPasskeyAutofill());
    inject(DestroyRef).onDestroy(() => this.stopPasskeyAutofill());
  }

  /** Starts passkey autofill, unless the browser can't, the mobile app has its own, or the 2FA step shows. */
  async startPasskeyAutofill(): Promise<void> {
    if (this.autofill || this.embedded.isEmbedded || this.requires2FA() || this.autofillFailures >= MAX_AUTOFILL_FAILURES) {
      return;
    }
    if (!(await this.webAuthnService.isAutofillAvailable()) || this.autofill || this.requires2FA()) {
      return;
    }

    const controller = new AbortController();
    const subscription = this.webAuthnService.loginWithAutofill(controller.signal).subscribe({
      next: () => {
        this.autofill = null;
        this.navigateAfterLogin();
      },
      error: (err) => {
        this.autofill = null;
        if (err?.name === 'AbortError') {
          return;
        }
        this.autofillFailures++;
        if (err?.name !== 'NotAllowedError') {
          this.errorMessage.set(this.lang.translate('error') + ': ' + (err?.message || 'Passkey failed'));
        }
        // A new request (with a fresh challenge), so autofill keeps working after a failed passkey.
        void this.startPasskeyAutofill();
      }
    });
    // A synchronous error has already cleared it; keep it only while still pending.
    if (!subscription.closed) {
      this.autofill = { controller, subscription };
    }
  }

  stopPasskeyAutofill(): void {
    if (!this.autofill) {
      return;
    }
    const { controller, subscription } = this.autofill;
    this.autofill = null;
    subscription.unsubscribe();
    controller.abort();
  }

  private navigateAfterLogin(): void {
    let returnUrl = this.route.snapshot.queryParams['returnUrl'] || '/pos';
    if (returnUrl === '/') {
      returnUrl = '/pos';
    }
    void this.router.navigateByUrl(returnUrl);
  }

  onSubmit(): void {
    if (this.loginForm.invalid) {
      return;
    }

    if (this.requires2FA() && !this.loginForm.value.twoFactorCode) {
      this.errorMessage.set(this.lang.t().enter_tfa);
      return;
    }

    this.stopPasskeyAutofill();
    this.isLoading.set(true);
    this.errorMessage.set('');

    const credentials = {
      userName: this.loginForm.value.userName!,
      password: this.loginForm.value.password!,
      twoFactorCode: this.loginForm.value.twoFactorCode || undefined
    };

    const rememberMe = this.loginForm.value.rememberMe ?? false;

    this.authService.login(credentials, rememberMe, this.turnstileToken()).subscribe({
      next: () => {
        this.isLoading.set(false);
        this.turnstileWidget()?.reset();
        this.navigateAfterLogin();
      },
      error: (err) => {
        this.isLoading.set(false);
        // The token was consumed by this attempt; a retry (or the 2FA step) needs a fresh one
        this.turnstileWidget()?.reset();
        if (isTurnstileFailure(err)) {
          this.errorMessage.set(this.lang.t().turnstile_failed);
          void this.startPasskeyAutofill();
          return;
        }
        if (err.status === 403) {
          this.requires2FA.set(true);
          this.errorMessage.set(''); // Clear any previous error
          return;
        }
        void this.startPasskeyAutofill();

        if (this.requires2FA()) {
          this.errorMessage.set(this.lang.t().invalid_tfa);
        } else {
          this.errorMessage.set(this.lang.t().invalid_login);
        }
        console.error('Login error', err);
      }
    });
  }

  onPasskeyLogin(): void {
    // The user name is optional: with one only that user's passkeys are offered, without one any passkey
    // for this site (the API finds the user from it).
    const userName = (this.loginForm.get('userName')?.value ?? '').trim() || undefined;

    this.stopPasskeyAutofill();
    this.autofillFailures = 0;
    this.isLoading.set(true);
    this.errorMessage.set('');

    this.webAuthnService.login(userName).subscribe({
      next: () => {
        this.isLoading.set(false);
        this.navigateAfterLogin();
      },
      error: (err) => {
        this.isLoading.set(false);
        void this.startPasskeyAutofill();
        // NotAllowedError: the user closed the browser's passkey dialog (or it timed out); nothing to report.
        if (err?.name === 'NotAllowedError' || err?.name === 'AbortError') {
          return;
        }
        this.errorMessage.set(this.lang.translate('error') + ': ' + (err.message || 'Passkey failed'));
        console.error('Passkey login error', err);
      }
    });
  }
}
