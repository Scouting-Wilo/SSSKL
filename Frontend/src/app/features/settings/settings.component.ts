import { Component, ChangeDetectionStrategy, inject, effect, signal, computed } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators, FormGroup, FormControl } from '@angular/forms';
import { AuthService, InfoRequest, InfoResponse, OwnerConfirmation, TwoFactorRequest, TwoFactorResponse } from '../../core/auth/auth.service';
import { PasskeyDto } from '../../core/models/passkey.model';
import { WebAuthnService } from '../auth/services/webauthn.service';
import { CommonModule } from '@angular/common';
import { ConfirmDialogModule } from '@openng/optimus-ui/confirmdialog';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { ButtonModule } from '@openng/optimus-ui/button';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { TagModule } from '@openng/optimus-ui/tag';
import { TabsModule } from '@openng/optimus-ui/tabs';
import { SelectButtonModule } from '@openng/optimus-ui/selectbutton';
import { DialogModule } from '@openng/optimus-ui/dialog';
import { FormsModule } from '@angular/forms';
import { FileUploadModule } from '@openng/optimus-ui/fileupload';
import { ThemeService } from '../../core/services/theme.service';
import { FestiveService } from '../../core/services/festive.service';
import { LanguageService } from '../../core/services/language.service';
import { PushNotificationService } from '../../core/services/push-notification.service';
import { ToggleSwitchModule } from '@openng/optimus-ui/toggleswitch';
import { NotificationPreferencesComponent } from './notification-preferences.component';
import * as QRCode from 'qrcode';

import { CardModule } from '@openng/optimus-ui/card';
import { ActivatedRoute } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { Observable, map, of, switchMap } from 'rxjs';
import { EmbeddedService } from '../../core/services/embedded.service';

const TABS = ['profile', 'security', 'twofactor', 'personaldata'] as const;
type SettingsTab = (typeof TABS)[number];

import { DevicesCardComponent } from './devices-card.component';
import { RetentionInfoComponent } from './retention-info.component';
import { FriendlyDatePipe } from '../../shared/pipes/friendly-date.pipe';
import { formatPhoneNumber, normalizePhoneNumber, phoneNumberValidator } from '../../shared/utils/phone-number';
@Component({
  selector: 'app-settings',
  standalone: true,
  imports: [FriendlyDatePipe, CommonModule, ReactiveFormsModule, FormsModule, ButtonModule, InputTextModule, TagModule, TabsModule, ConfirmDialogModule, SelectButtonModule, CardModule, DialogModule, FileUploadModule, ToggleSwitchModule, NotificationPreferencesComponent, DevicesCardComponent, RetentionInfoComponent],
  providers: [ConfirmationService],
  template: `
    <div class="max-w-3xl mx-auto">
      <h1 class="text-2xl font-bold mb-4 text-surface-900 dark:text-surface-0">{{ embedded ? tabTitle() : ls.t().user_settings }}</h1>
      <p-card>

      <p-tabs [value]="activeTab()">
        <!-- The mobile app has native settings and opens one tab at a time (?tab=...). -->
        @if (!embedded) {
          <p-tablist>
              <p-tab value="profile">{{ ls.t().profile }}</p-tab>
              <p-tab value="security">{{ ls.t().security }}</p-tab>
              <p-tab value="twofactor">{{ ls.t().tfa }}</p-tab>
              <p-tab value="personaldata">{{ ls.t().personal_data }}</p-tab>
          </p-tablist>
        }
        
        <p-tabpanels>
            <!-- Profile Tab -->
            <p-tabpanel value="profile">
              <div class="mt-4 flex flex-col gap-6">
                @if (authService.currentUser(); as user) {
                  <div class="p-4 bg-surface-50 dark:bg-surface-800/50 rounded-lg border border-surface-200 dark:border-surface-700">
                    <h3 class="text-xl font-semibold mb-4 flex items-center gap-2">
                      <i class="pi pi-shield text-primary"></i>
                      {{ ls.t().roles }}
                    </h3>
                    <div class="flex gap-2 flex-wrap">
                      @for (role of user.roles; track role) {
                        <p-tag [value]="role" [severity]="getRoleSeverity(role)"></p-tag>
                      }
                      @if (!user.roles || user.roles.length === 0) {
                        <span class="text-surface-500 text-sm">{{ ls.t().no_roles }}</span>
                      }
                    </div>
                  </div>
                }
                
                <!-- The mobile app sets the colour mode natively and has no web push. -->
                @if (!embedded) {
                <div class="p-4 bg-surface-50 dark:bg-surface-800/50 rounded-lg border border-surface-200 dark:border-surface-700">
                  <h3 class="text-xl font-semibold mb-4 flex items-center gap-2">
                    <i class="pi pi-palette text-primary"></i>
                    {{ ls.t().color_mode }}
                  </h3>
                  <p-selectbutton 
                    [options]="themeOptions" 
                    [ngModel]="themeService.mode()" 
                    (ngModelChange)="themeService.setMode($event)" 
                    [allowEmpty]="false"
                    size="small"
                    styleClass="w-full">
                    <ng-template #item let-item>
                        <div class="flex items-center justify-center gap-2 px-1 sm:px-2 min-w-0">
                            <i [class]="item.icon"></i>
                            <span class="truncate">{{item.label}}</span>
                        </div>
                    </ng-template>
                  </p-selectbutton>
                  <p class="text-sm text-surface-500 mt-3">
                    {{ ls.t().color_mode_desc }}
                  </p>
                  <!-- Only in the Christmas season (or when the admins turned it on), else the switch does nothing. -->
                  @if (festive.seasonActive()) {
                    <div class="flex items-center justify-between gap-4 mt-4 pt-4 border-t border-surface-200 dark:border-surface-700">
                      <div class="flex flex-col gap-1 min-w-0 flex-1">
                        <label for="festiveToggle" class="font-semibold">{{ ls.t().festive_toggle }}</label>
                        <p id="festiveToggleDesc" class="text-sm text-surface-500 leading-tight m-0">{{ ls.t().festive_toggle_desc }}</p>
                      </div>
                      <p-toggleswitch inputId="festiveToggle"
                                      [ngModel]="festive.enabled()" (ngModelChange)="festive.setEnabled($event)" />
                    </div>
                  }
                </div>

                <div class="p-4 bg-surface-50 dark:bg-surface-800/50 rounded-lg border border-surface-200 dark:border-surface-700">
                  <h3 class="text-xl font-semibold mb-2 flex items-center gap-2">
                    <i class="pi pi-bell text-primary"></i>
                    {{ ls.t().push_notifications }}
                  </h3>
                  <div class="flex items-center justify-between gap-4">
                    <div class="flex flex-col gap-1 min-w-0 flex-1">
                      <p class="text-sm text-surface-500 leading-tight">
                        {{ ls.t().push_notifications_desc }}
                      </p>
                      @if (!pushService.isSupported()) {
                        <p class="text-xs text-orange-500">
                          <i class="pi pi-exclamation-triangle mr-1"></i>
                          {{ ls.t().push_unsupported }}
                        </p>
                      }
                    </div>
                    <p-toggleswitch 
                      [ngModel]="pushService.isEnabled()" 
                      (ngModelChange)="$event ? pushService.subscribe() : pushService.unsubscribe()"
                      [disabled]="!pushService.isSupported()">
                    </p-toggleswitch>
                  </div>
                </div>

                <app-notification-preferences />
                }

                <div class="p-4 bg-surface-50 dark:bg-surface-800/50 rounded-lg border border-surface-200 dark:border-surface-700">
                  <h3 class="text-xl font-semibold mb-4 flex items-center gap-2">
                    <i class="pi pi-user text-primary"></i>
                    {{ ls.t().profile }}
                  </h3>

                  <!-- Profile Picture Section moved to User Profile Drawer -->

                  <form [formGroup]="form" (ngSubmit)="onSubmit()" class="flex flex-col gap-5">
                    <div class="flex flex-col gap-2">
                      <label for="name" class="font-semibold cursor-pointer">{{ ls.t().first_name }}</label>
                      <input pInputText id="name" formControlName="name" class="w-full text-lg p-3" />
                    </div>

                    <div class="flex flex-col gap-2">
                      <label for="surname" class="font-semibold cursor-pointer">{{ ls.t().last_name }}</label>
                      <input pInputText id="surname" formControlName="surname" class="w-full text-lg p-3" />
                    </div>

                    <div class="flex flex-col gap-2">
                      <label for="phoneNumber" class="font-semibold cursor-pointer">{{ ls.t().phone_number }}</label>
                      <input pInputText id="phoneNumber" type="tel" autocomplete="tel" formControlName="phoneNumber" class="w-full text-lg p-3"
                        aria-describedby="phoneNumber-hint" [attr.aria-invalid]="form.controls['phoneNumber'].invalid" />
                      @if (form.controls['phoneNumber'].invalid) {
                        <small class="text-red-600 dark:text-red-400" role="alert">{{ ls.t().phone_number_invalid }}</small>
                      }
                      <small id="phoneNumber-hint" class="text-surface-600 dark:text-surface-300">{{ ls.t().phone_number_hint }}</small>
                    </div>

                    <div class="flex justify-end mt-4">
                      <p-button 
                        type="submit" 
                        [label]="ls.t().save_changes" 
                        [loading]="isLoading()" 
                        [disabled]="form.invalid || form.pristine || isLoading()"
                        icon="pi pi-check"
                      ></p-button>
                    </div>
                  </form>
                </div>
              </div>
            </p-tabpanel>

            <!-- Account Security Tab -->
            <p-tabpanel value="security">
               <div class="flex flex-col gap-6 mt-4">
                 @if (identityInfo(); as info) {
                    <div class="p-4 bg-surface-50 dark:bg-surface-800/50 rounded-lg border border-surface-200 dark:border-surface-700">
                       <h3 class="text-xl font-semibold mb-4 flex items-center gap-2">
                         <i class="pi pi-envelope text-primary"></i>
                         {{ ls.t().email_status }}
                       </h3>
                       <div class="flex items-center gap-3">
                         <span class="text-surface-700 dark:text-surface-300 font-medium">{{ info.email }}</span>
                         @if (info.isEmailConfirmed) {
                           <p-tag severity="success" [value]="ls.t().confirmed"></p-tag>
                         } @else {
                           <p-tag severity="warn" [value]="ls.t().unconfirmed"></p-tag>
                         }
                       </div>
                    </div>
                 } @else {
                    <div class="flex justify-center p-4">
                       <i class="pi pi-spin pi-spinner text-2xl text-surface-500"></i>
                    </div>
                 }

                 <div class="p-4 bg-surface-50 dark:bg-surface-800/50 rounded-lg border border-surface-200 dark:border-surface-700">
                   <h3 class="text-xl font-semibold mb-4 flex items-center gap-2">
                     <i class="pi pi-lock text-primary"></i>
                     {{ ls.t().security }}
                   </h3>
                   <form [formGroup]="securityForm" (ngSubmit)="onSecuritySubmit()" class="flex flex-col gap-5">
                     <div class="flex flex-col gap-2">
                       <label for="newEmail" class="font-semibold cursor-pointer">{{ ls.t().new_email }}</label>
                       <input pInputText id="newEmail" type="email" formControlName="newEmail" class="w-full text-lg p-3" [placeholder]="ls.t().email_placeholder" aria-describedby="newEmailHint" />
                       <small id="newEmailHint" class="text-surface-500">{{ hasPassword() ? ls.t().email_change_needs_password : ls.t().email_change_needs_passkey }}</small>
                     </div>
                     
                     <div class="flex flex-col gap-2 mt-4">
                       <label for="oldPassword" class="font-semibold cursor-pointer">{{ ls.t().current_password }}</label>
                       <input pInputText id="oldPassword" type="password" formControlName="oldPassword" class="w-full text-lg p-3" [placeholder]="ls.t().password_placeholder" />
                     </div>
                     
                     <div class="flex flex-col gap-2">
                       <label for="newPassword" class="font-semibold cursor-pointer">{{ ls.t().new_password }}</label>
                       <input pInputText id="newPassword" type="password" formControlName="newPassword" class="w-full text-lg p-3" [placeholder]="ls.t().new_password_placeholder" />
                     </div>
                     
                     <div class="flex justify-end mt-4">
                       <p-button 
                         type="submit" 
                         [label]="ls.t().update_security" 
                         [loading]="isSecurityLoading()" 
                         [disabled]="securityForm.invalid || isSecurityLoading() || !isSecurityFormValid()"
                         icon="pi pi-lock"
                       ></p-button>
                     </div>
                    </form>
                  </div>

                 <div class="p-4 bg-surface-50 dark:bg-surface-800/50 rounded-lg border border-surface-200 dark:border-surface-700">
                    <h3 class="text-xl font-semibold mb-4 flex items-center gap-2">
                      <i class="pi pi-key text-primary"></i>
                      {{ ls.t().passkeys_title }}
                    </h3>
                    <p class="text-sm text-surface-500 mb-4">
                      {{ ls.t().passkeys_description }}
                    </p>
                    
                    <div class="flex flex-col gap-3 mb-4">
                      @for (passkey of passkeys(); track passkey.credentialIdBase64) {
                        <div class="flex items-center justify-between p-3 bg-surface-0 dark:bg-surface-900 rounded border border-surface-200 dark:border-surface-700">
                          <div class="flex flex-col gap-1">
                            <span class="font-medium">{{ passkey.displayName || ('Passkey ' + ($index + 1)) }}</span>
                            <span class="text-xs text-surface-500">{{ passkey.createdAt | friendlyDate }}</span>
                          </div>
                          <p-button 
                            icon="pi pi-trash" 
                            severity="danger" 
                            [text]="true" 
                            (onClick)="onDeletePasskey(passkey.credentialIdBase64)"
                          ></p-button>
                        </div>
                      }
                      @if (passkeys().length === 0) {
                        <div class="text-center py-4 text-surface-500 italic">
                          {{ ls.t().no_passkeys }}
                        </div>
                      }
                    </div>

                    <div class="flex justify-start">
                      <p-button 
                        [label]="ls.t().add_passkey" 
                        icon="pi pi-plus" 
                        (onClick)="onRegisterPasskey()" 
                        [loading]="isPasskeyRegistering()"
                        severity="secondary"
                      ></p-button>
                    </div>
                 </div>

                 <app-devices-card />
               </div>
            </p-tabpanel>

            <!-- 2FA Tab -->
            <p-tabpanel value="twofactor">
               <div class="mt-4 flex flex-col gap-6">
                 @if (isTwoFactorLoading() && !twoFactorInfo()) {
                    <div class="flex justify-center p-4">
                       <i class="pi pi-spin pi-spinner text-2xl text-surface-500"></i>
                    </div>
                 } @else if (twoFactorInfo(); as tfa) {
                    
                    @if (!tfa.isTwoFactorEnabled) {
                       <div class="p-4 bg-surface-50 dark:bg-surface-800/50 rounded-lg border border-surface-200 dark:border-surface-700">
                         <h3 class="text-xl font-semibold mb-4 flex items-center gap-2">
                            <i class="pi pi-shield text-primary"></i>
                            {{ ls.t().enable_tfa }}
                         </h3>
                         <p class="text-surface-600 dark:text-surface-400 mb-4 leading-relaxed">
                            {{ ls.t().tfa_desc }}
                         </p>

                         <div class="flex flex-col md:flex-row gap-4 items-start">
                            @if (qrCodeDataUrl()) {
                               <div class="bg-white p-2 rounded shadow-sm flex-shrink-0">
                                  <img [src]="qrCodeDataUrl()" alt="2FA QR Code" class="w-40 h-40 block" />
                               </div>
                            }
                            <div class="bg-surface-0 dark:bg-surface-900 p-4 rounded border-l-4 border-primary flex-1 w-full">
                               <span class="block text-sm font-semibold text-surface-500 mb-1">{{ ls.t().shared_key }}</span>
                               <span class="font-mono text-lg tracking-wider text-surface-900 dark:text-surface-0 select-all">{{ tfa.sharedKey }}</span>
                            </div>
                         </div>

                         <form [formGroup]="twoFactorForm" (ngSubmit)="onEnable2FA()" class="flex flex-col gap-3 mt-4">
                           <label for="code" class="font-semibold text-surface-900 dark:text-surface-0">{{ ls.t().verify_code }}</label>
                           <input 
                              pInputText 
                              id="code" 
                              formControlName="code" 
                              [placeholder]="ls.t().digit_code" 
                              class="w-full text-lg tracking-[0.2em] font-mono text-center max-w-sm" 
                              maxlength="6"
                           />
                           <p-button 
                              type="submit" 
                              [label]="ls.t().verify_enable" 
                              [disabled]="twoFactorForm.invalid || isTwoFactorLoading()"
                              [loading]="isTwoFactorLoading()">
                           </p-button>
                         </form>
                       </div>
                    } @else {
                       <div class="p-4 bg-surface-50 dark:bg-surface-800/50 rounded-lg border border-surface-200 dark:border-surface-700 border-l-primary border-l-4">
                         <h3 class="text-xl font-semibold mb-4 flex items-center gap-2">
                            <i class="pi pi-shield text-primary"></i>
                            {{ ls.t().tfa_enabled_title }}
                         </h3>
                         <p class="text-surface-600 dark:text-surface-400 mb-4" [innerHTML]="ls.translate('tfa_enabled_desc', { count: tfa.recoveryCodesLeft })"></p>
                         
                         @if (tfa.recoveryCodes && tfa.recoveryCodes.length > 0) {
                            <div class="bg-surface-0 dark:bg-surface-900 p-4 rounded border border-surface-200 dark:border-surface-700 mt-2">
                               <h4 class="font-semibold text-danger m-0 mb-3">{{ ls.t().save_recovery_codes }}</h4>
                               <p class="text-sm text-surface-500 mb-3">{{ ls.t().recovery_codes_desc }}</p>
                               <div class="grid grid-cols-2 gap-2 font-mono text-sm">
                                  @for (code of tfa.recoveryCodes; track code) {
                                     <div class="bg-surface-100 dark:bg-surface-800 p-2 rounded text-center">{{ code }}</div>
                                  }
                               </div>
                            </div>
                         }
                         
                         <p class="text-surface-600 dark:text-surface-400 mt-4 mb-0 max-w-sm">{{ ls.t().tfa_confirm_intro }}</p>
                         <div class="flex flex-col gap-2 mt-3 max-w-sm">
                            <label for="tfaPassword" class="font-semibold">{{ ls.t().tfa_confirm_password_label }}</label>
                            <input pInputText id="tfaPassword" type="password" autocomplete="current-password" [formControl]="tfaPasswordControl" class="w-full p-3" />
                         </div>
                         <div class="flex flex-col gap-2 mt-3 max-w-sm">
                            <label for="tfaConfirm" class="font-semibold">{{ ls.t().tfa_confirm_label }}</label>
                            <input pInputText id="tfaConfirm" type="text" inputmode="text" autocomplete="one-time-code" [formControl]="tfaConfirmControl" class="w-full p-3" aria-describedby="tfaConfirmHint" />
                            <small id="tfaConfirmHint" class="text-surface-500">{{ ls.t().tfa_confirm_hint }}</small>
                         </div>

                         <div class="flex gap-3 mt-4">
                            <p-button 
                               severity="danger" 
                               [label]="ls.t().disable_tfa" 
                               (onClick)="onDisable2FA()"
                               [disabled]="!tfaPasswordControl.value"
                               [loading]="isTwoFactorLoading()">
                            </p-button>
                            <p-button 
                               severity="secondary" 
                               [label]="ls.t().reset_recovery" 
                               (onClick)="onResetRecoveryCodes()"
                               [disabled]="!tfaPasswordControl.value"
                               [loading]="isTwoFactorLoading()">
                            </p-button>
                         </div>
                       </div>
                    }
                 }
                </div>
             </p-tabpanel>

            <!-- Personal Data Tab -->
            <p-tabpanel value="personaldata">
               <div class="mt-4 flex flex-col gap-6">
                 <div class="p-4 bg-surface-50 dark:bg-surface-800/50 rounded-lg border border-surface-200 dark:border-surface-700">
                   <h3 class="text-xl font-semibold mb-4 flex items-center gap-2">
                     <i class="pi pi-download text-primary"></i>
                     {{ ls.t().download_data_title }}
                   </h3>
                   <p class="text-surface-600 dark:text-surface-400 mb-4 leading-relaxed">
                      {{ ls.t().download_data_desc }}
                   </p>
                   <div class="text-left">
                     <p-button 
                       [label]="ls.t().download_btn" 
                       (onClick)="onDownloadPersonalData()"
                       [loading]="isDownloadingPersonalData()"
                       icon="pi pi-download">
                     </p-button>
                   </div>
                 </div>

                 <app-retention-info />

                 <div class="p-4 bg-red-50 dark:bg-red-950/20 rounded-lg border border-red-200 dark:border-red-800">
                   <h3 class="text-xl font-semibold mb-4 flex items-center gap-2 text-red-700 dark:text-red-400">
                     <i class="pi pi-trash"></i>
                     {{ ls.t().delete_account_title }}
                   </h3>
                   <p class="text-red-600 dark:text-red-300 mb-4 leading-relaxed">
                      {{ ls.t().delete_account_desc }}
                   </p>
                   <div class="text-left">
                     <p-button 
                       [label]="ls.t().delete_account_btn" 
                       severity="danger"
                       (onClick)="onDeleteAccount()"
                       [loading]="isDeletingAccount()"
                       icon="pi pi-trash">
                     </p-button>
                   </div>
                 </div>
               </div>
            </p-tabpanel>
        </p-tabpanels>
      </p-tabs>
      <p-confirm-dialog />
      
      <p-dialog [(visible)]="showPasskeyDialog" [header]="ls.t().passkey_name" [modal]="true" [style]="{width: '450px'}">
        <div class="flex flex-col gap-4 mt-2">
          <p>{{ ls.t().enter_passkey_name }}</p>
          <div class="flex flex-col gap-2">
            <label for="passkeyNameInput" class="font-semibold">{{ ls.t().passkey_name }}</label>
            <input pInputText id="passkeyNameInput" [(ngModel)]="passkeyName" [placeholder]="ls.t().passkey_name_placeholder" class="w-full text-lg p-3" (keydown.enter)="confirmPasskeyRegistration()"/>
          </div>
          @if (passkeyNeedsConfirmation()) {
            <p class="m-0 text-surface-600 dark:text-surface-400">{{ ls.t().passkey_confirm_intro }}</p>
            @if (hasPassword()) {
              <div class="flex flex-col gap-2">
                <label for="passkeyPassword" class="font-semibold">{{ ls.t().tfa_confirm_password_label }}</label>
                <input pInputText id="passkeyPassword" type="password" autocomplete="current-password" [formControl]="passkeyPasswordControl" class="w-full p-3" />
              </div>
            }
            @if (twoFactorInfo()?.isTwoFactorEnabled) {
              <div class="flex flex-col gap-2">
                <label for="passkeyCode" class="font-semibold">{{ ls.t().tfa_confirm_label }}</label>
                <input pInputText id="passkeyCode" type="text" autocomplete="one-time-code" [formControl]="passkeyCodeControl" class="w-full p-3" aria-describedby="passkeyCodeHint" />
                <small id="passkeyCodeHint" class="text-surface-500">{{ ls.t().tfa_confirm_hint }}</small>
              </div>
            } @else if (!hasPassword()) {
              <p class="m-0 text-sm text-surface-500">{{ ls.t().passkey_confirm_with_passkey }}</p>
            }
          }
        </div>
        <ng-template #footer>
          <div class="flex justify-end gap-2">
            <p-button [label]="ls.t().cancel" severity="secondary" [text]="true" (onClick)="showPasskeyDialog.set(false)"></p-button>
            <p-button [label]="ls.t().confirm" (onClick)="confirmPasskeyRegistration()" [disabled]="hasPassword() && passkeyNeedsConfirmation() && !passkeyPasswordControl.value"></p-button>
          </div>
        </ng-template>
      </p-dialog>
      </p-card>
    </div>
  `,
  styles: `
    :host ::ng-deep {
      .p-selectbutton {
        display: flex;
        width: 100%;
      }
      .p-selectbutton .p-button {
        flex: 1;
        min-width: 0;
        padding-left: 0.5rem;
        padding-right: 0.5rem;
      }
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class SettingsComponent {
  authService = inject(AuthService);
  webAuthnService = inject(WebAuthnService);
  themeService = inject(ThemeService);
  protected readonly festive = inject(FestiveService);
  ls = inject(LanguageService);
  pushService = inject(PushNotificationService);
  private fb = inject(FormBuilder);
  private messageService = inject(MessageService);
  private confirmationService = inject(ConfirmationService);
  protected readonly embedded = inject(EmbeddedService).isEmbedded;

  /**
   * The tab to open, from ?tab= (the mobile app links to one tab at a time). Follows the query, because the
   * app reuses this page when it opens another tab (settings?tab=security, then ?tab=personaldata).
   */
  private readonly queryParams = toSignal(inject(ActivatedRoute).queryParamMap);
  protected readonly activeTab = computed<SettingsTab>(() => {
    const tab = this.queryParams()?.get('tab');
    return TABS.includes(tab as SettingsTab) ? (tab as SettingsTab) : 'profile';
  });

  protected readonly tabTitle = computed(() => {
    const t = this.ls.t();
    const titles: Record<SettingsTab, string> = {
      profile: t.profile,
      security: t.security,
      twofactor: t.tfa,
      personaldata: t.personal_data,
    };
    return titles[this.activeTab()];
  });

  form: FormGroup = this.fb.group({
    name: [''],
    surname: [''],
    phoneNumber: ['', phoneNumberValidator]
  });

  securityForm: FormGroup = this.fb.group({
    newEmail: ['', [Validators.email]],
    oldPassword: [''],
    newPassword: ['']
  });

  /** Code from the authenticator or the password: the API needs it to turn 2FA off or reset its codes. */
  tfaPasswordControl = new FormControl('', { nonNullable: true });
  tfaConfirmControl = new FormControl('', { nonNullable: true });

  /** Confirmation for a new passkey: the password and, with 2FA on, a code (empty: a passkey). */
  passkeyPasswordControl = new FormControl('', { nonNullable: true });
  passkeyCodeControl = new FormControl('', { nonNullable: true });

  twoFactorForm: FormGroup = this.fb.group({
    code: ['', [Validators.required, Validators.minLength(6), Validators.maxLength(6)]]
  });

  isLoading = signal(false);
  isSecurityLoading = signal(false);
  isTwoFactorLoading = signal(false);
  isDownloadingPersonalData = signal(false);
  isDeletingAccount = signal(false);
  isPasskeyRegistering = signal(false);
  identityInfo = signal<InfoResponse | null>(null);
  twoFactorInfo = signal<TwoFactorResponse | null>(null);
  passkeys = signal<PasskeyDto[]>([]);
  qrCodeDataUrl = signal<string | null>(null);
  showPasskeyDialog = signal(false);
  passkeyName = signal('');

  /** Passkey-only accounts (no password) confirm changes with a passkey. Unknown until loaded: assume a password. */
  hasPassword = computed(() => this.identityInfo()?.hasPassword ?? true);

  /**
   * Whether adding a passkey needs a confirmation: always with a password, 2FA or an existing passkey. An account
   * with none of them has nothing to confirm with.
   */
  passkeyNeedsConfirmation = computed(() =>
    this.hasPassword() || !!this.twoFactorInfo()?.isTwoFactorEnabled || this.passkeys().length > 0);



  themeOptions = [
    { label: 'Auto', value: 'auto', icon: 'pi pi-desktop' },
    { label: 'Light', value: 'light', icon: 'pi pi-sun' },
    { label: 'Dark', value: 'dark', icon: 'pi pi-moon' }
  ];

  constructor() {
    effect(() => {
      const user = this.authService.currentUser();
      if (user) {
        this.form.patchValue({
          name: user.name || '',
          surname: user.surname || '',
          phoneNumber: formatPhoneNumber(user.phoneNumber)
        }, { emitEvent: false });
      }
    });

    this.fetchIdentityInfo();
    this.fetchTwoFactorInfo();
    this.fetchPasskeys();
  }

  fetchIdentityInfo() {
    this.authService.getIdentityInfo().subscribe({
      next: (info) => {
        this.identityInfo.set(info);
        this.tryGenerateQrCode();
      },
      error: (err) => console.error('Failed to fetch identity info:', err)
    });
  }

  fetchTwoFactorInfo() {
    this.isTwoFactorLoading.set(true);
    this.authService.manage2fa({}).subscribe({
      next: (info) => {
        this.twoFactorInfo.set(info);
        this.isTwoFactorLoading.set(false);
        this.tryGenerateQrCode();
      },
      error: (err) => {
        console.error('Failed to fetch 2FA info:', err);
        this.isTwoFactorLoading.set(false);
      }
    });
  }

  tryGenerateQrCode() {
    const tfa = this.twoFactorInfo();
    const identity = this.identityInfo();

    if (tfa && !tfa.isTwoFactorEnabled && identity?.email) {
      const uri = `otpauth://totp/SSSKL:${encodeURIComponent(identity.email)}?secret=${tfa.sharedKey}&issuer=SSSKL`;
      QRCode.toDataURL(uri, { width: 200, margin: 1, color: { dark: '#000000', light: '#ffffff' } })
        .then(url => {
          this.qrCodeDataUrl.set(url);
        })
        .catch(err => console.error('Failed to generate QR code', err));
    } else {
      this.qrCodeDataUrl.set(null);
    }
  }

  getRoleSeverity(role: string): 'success' | 'info' | 'warn' | 'danger' | 'secondary' | 'contrast' {
    const r = role.toLowerCase();
    if (r === 'admin') return 'danger';
    if (r === 'kiosk') return 'warn';
    if (r === 'user') return 'info';
    return 'secondary';
  }

  onSubmit() {
    if (this.form.invalid) return;

    this.isLoading.set(true);
    const formData = this.form.value;

    this.authService.updateMe({
      name: formData.name || null,
      surname: formData.surname || null,
      // An empty field clears the number (null would leave it as it is); the API stores it as +31612345678
      phoneNumber: normalizePhoneNumber(formData.phoneNumber) ?? formData.phoneNumber
    }).subscribe({
      next: () => {
        this.isLoading.set(false);
        this.form.markAsPristine();
        this.messageService.add({
          severity: 'success',
          summary: this.ls.t().success,
          detail: this.ls.t().settings_updated
        });
      },
      error: (err) => {
        this.isLoading.set(false);
        this.messageService.add({
          severity: 'error',
          summary: this.ls.t().error,
          detail: this.ls.t().settings_update_failed
        });
        console.error('Failed to update settings:', err);
      }
    });
  }

  isSecurityFormValid(): boolean {
    const { newEmail, oldPassword, newPassword } = this.securityForm.value;
    // Form is not "valid" to submit if all fields are empty
    if (!newEmail && !oldPassword && !newPassword) return false;

    // A new password needs the old one; the old one alone is only for confirming a new email address
    if (!oldPassword && newPassword) return false;
    if (oldPassword && !newPassword && !newEmail) return false;

    return true;
  }

  onSecuritySubmit() {
    if (this.securityForm.invalid || !this.isSecurityFormValid()) return;

    this.isSecurityLoading.set(true);
    const formData = this.securityForm.value;

    const payload: InfoRequest = {};
    if (formData.newEmail) payload.newEmail = formData.newEmail;
    if (formData.oldPassword) payload.oldPassword = formData.oldPassword;
    if (formData.newPassword) payload.newPassword = formData.newPassword;

    // Without a password, a new email address is confirmed with one of the account's passkeys.
    const confirmed: Observable<InfoRequest> = payload.newEmail && !this.hasPassword()
      ? this.webAuthnService.confirmWithPasskey().pipe(map(passkeyCredential => ({ ...payload, passkeyCredential })))
      : of(payload);

    confirmed.pipe(switchMap(request => this.authService.updateIdentityInfo(request))).subscribe({
      next: (info) => {
        this.isSecurityLoading.set(false);
        // Reset the form so fields are cleared, except we don't strictly need to redirect
        this.securityForm.reset();
        this.identityInfo.set(info);
        this.messageService.add({
          severity: 'success',
          summary: this.ls.t().success,
          detail: this.ls.t().security_updated
        });
      },
      error: (err) => {
        this.isSecurityLoading.set(false);
        this.messageService.add({
          severity: 'error',
          summary: this.ls.t().error,
          detail: isReauthenticationError(err) || isPasskeyCancelled(err) ? this.ls.t().reauthentication_failed : this.ls.t().security_update_failed
        });
        console.error('Failed to update security settings:', err);
      }
    });
  }

  onEnable2FA() {
    if (this.twoFactorForm.invalid) return;

    this.isTwoFactorLoading.set(true);
    this.authService.manage2fa({
      enable: true,
      twoFactorCode: this.twoFactorForm.value.code
    }).subscribe({
      next: (info) => {
        this.twoFactorInfo.set(info);
        this.isTwoFactorLoading.set(false);
        this.twoFactorForm.reset();
        this.messageService.add({
          severity: 'success',
          summary: this.ls.t().success,
          detail: this.ls.t().tfa_success
        });
      },
      error: (err) => {
        this.isTwoFactorLoading.set(false);
        this.messageService.add({
          severity: 'error',
          summary: this.ls.t().error,
          detail: this.ls.t().tfa_failed
        });
      }
    });
  }

  /**
   * The password plus the second factor as the API wants them: the typed authenticator or recovery code, or, when
   * no code is typed, a passkey the browser asks for.
   */
  private tfaConfirmation(): Observable<{ password: string; twoFactorCode?: string; passkeyCredential?: unknown }> {
    const password = this.tfaPasswordControl.value;
    const code = this.tfaConfirmControl.value.trim();
    return code
      ? of({ password, twoFactorCode: code })
      : this.webAuthnService.confirmWithPasskey().pipe(map(passkeyCredential => ({ password, passkeyCredential })));
  }

  onDisable2FA() {
    this.changeTwoFactor({ enable: false }, this.ls.t().tfa_disabled);
  }

  onResetRecoveryCodes() {
    this.changeTwoFactor({ resetRecoveryCodes: true }, this.ls.t().recovery_reset_success);
  }

  private changeTwoFactor(change: TwoFactorRequest, successDetail: string) {
    this.isTwoFactorLoading.set(true);
    this.tfaConfirmation().pipe(
      switchMap(confirmation => this.authService.manage2fa({ ...change, ...confirmation }))
    ).subscribe({
      next: (info) => {
        this.twoFactorInfo.set(info);
        this.isTwoFactorLoading.set(false);
        this.tfaPasswordControl.reset();
        this.tfaConfirmControl.reset();
        this.messageService.add({
          severity: 'success',
          summary: this.ls.t().success,
          detail: successDetail
        });
      },
      error: (err) => {
        this.isTwoFactorLoading.set(false);
        this.messageService.add({
          severity: 'error',
          summary: this.ls.t().error,
          detail: isReauthenticationError(err) || isPasskeyCancelled(err) ? this.ls.t().reauthentication_failed : this.ls.t().error
        });
      }
    });
  }

  onDownloadPersonalData() {
    this.isDownloadingPersonalData.set(true);
    this.authService.downloadPersonalData().subscribe({
      next: (blob) => {
        const url = window.URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = 'PersonalData.json';
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        window.URL.revokeObjectURL(url);

        this.isDownloadingPersonalData.set(false);
        this.messageService.add({
          severity: 'success',
          summary: this.ls.t().success,
          detail: this.ls.t().success
        });
      },
      error: (err) => {
        this.isDownloadingPersonalData.set(false);
        console.error('Failed to download personal data:', err);
        this.messageService.add({
          severity: 'error',
          summary: this.ls.t().error,
          detail: this.ls.t().error
        });
      }
    });
  }

  onDeleteAccount() {
    this.confirmationService.confirm({
      message: this.ls.t().confirm_delete_account,
      header: this.ls.t().confirm_delete_account_title,
      icon: 'pi pi-exclamation-triangle',
      acceptButtonStyleClass: 'p-button-danger',
      rejectButtonStyleClass: 'p-button-secondary p-button-text',
      accept: () => {
        this.isDeletingAccount.set(true);
        this.authService.deleteAccount().subscribe({
          next: () => {
            this.isDeletingAccount.set(false);
            this.messageService.add({
              severity: 'success',
              summary: this.ls.t().success,
              detail: this.ls.t().account_deleted
            });
            // Give some time for the message to show before logging out
            setTimeout(() => {
              this.authService.logout();
            }, 1000);
          },
          error: (err) => {
            this.isDeletingAccount.set(false);
            // 409: the saldo isn't zero yet; the API explains it in Dutch.
            const detail = err?.status === 409 && typeof err.error?.detail === 'string' ? err.error.detail : this.ls.t().error;
            this.messageService.add({
              severity: err?.status === 409 ? 'warn' : 'error',
              summary: this.ls.t().error,
              detail,
              life: err?.status === 409 ? 8000 : undefined
            });
            console.error('Failed to delete account:', err);
          }
        });
      }
    });
  }

  fetchPasskeys() {
    this.authService.getPasskeys().subscribe({
      next: (keys) => this.passkeys.set(keys),
      error: (err) => console.error('Failed to fetch passkeys:', err)
    });
  }

  onRegisterPasskey() {
    this.passkeyName.set('');
    this.passkeyPasswordControl.reset();
    this.passkeyCodeControl.reset();
    this.showPasskeyDialog.set(true);
  }

  /**
   * What the API wants before it hands out the options for a new passkey: the password (when the account has one) and,
   * when 2FA is on or there is no password, the typed code or else a passkey the browser asks for.
   */
  private passkeyConfirmation(): Observable<OwnerConfirmation> {
    if (!this.passkeyNeedsConfirmation()) return of({});

    const password = this.hasPassword() ? this.passkeyPasswordControl.value : undefined;
    const needsSecondFactor = !!this.twoFactorInfo()?.isTwoFactorEnabled || !this.hasPassword();
    if (!needsSecondFactor) return of({ password });

    const code = this.passkeyCodeControl.value.trim();
    return code
      ? of({ password, twoFactorCode: code })
      : this.webAuthnService.confirmWithPasskey().pipe(map(passkeyCredential => ({ password, passkeyCredential })));
  }

  confirmPasskeyRegistration() {
    this.showPasskeyDialog.set(false);
    this.isPasskeyRegistering.set(true);
    this.passkeyConfirmation().pipe(
      switchMap(confirmation => this.webAuthnService.register(confirmation, this.passkeyName()))
    ).subscribe({
      next: () => {
        this.isPasskeyRegistering.set(false);
        this.messageService.add({
          severity: 'success',
          summary: this.ls.t().success,
          detail: this.ls.t().passkey_registered
        });
        this.fetchPasskeys();
      },
      error: (err) => {
        this.isPasskeyRegistering.set(false);
        this.passkeyPasswordControl.reset();
        this.passkeyCodeControl.reset();
        this.messageService.add({
          severity: 'error',
          summary: this.ls.t().error,
          detail: isReauthenticationError(err) ? this.ls.t().reauthentication_failed : (err.message || 'Error occurred during passkey registration.')
        });
        console.error('Passkey registration error', err);
      }
    });
  }

  onDeletePasskey(credentialIdBase64: string) {
    this.confirmationService.confirm({
      message: this.ls.t().confirm_delete_passkey,
      header: this.ls.t().confirm_delete_title,
      icon: 'pi pi-exclamation-triangle',
      accept: () => {
        this.authService.deletePasskey(credentialIdBase64).subscribe({
          next: () => {
            this.messageService.add({
              severity: 'success',
              summary: this.ls.t().success,
              detail: this.ls.t().passkey_deleted
            });
            this.fetchPasskeys();
          },
          error: (err) => {
            this.messageService.add({
              severity: 'error',
              summary: this.ls.t().error,
              detail: this.ls.t().error
            });
            console.error('Failed to delete passkey:', err);
          }
        });
      }
    });
  }


}

/** The API's 400 when a change needs the current password or an authenticator code that was missing or wrong. */
export function isReauthenticationError(err: unknown): boolean {
  const errors = (err as { error?: { errors?: Record<string, unknown> } } | null)?.error?.errors;
  return !!errors && 'ReauthenticationRequired' in errors;
}

/** True when the browser's passkey dialog was closed or failed (WebAuthn reports NotAllowedError). */
export function isPasskeyCancelled(err: unknown): boolean {
  return (err as { name?: string } | null)?.name === 'NotAllowedError';
}
