import { Component, ChangeDetectionStrategy, inject, signal, OnInit, DestroyRef, ElementRef, afterNextRender } from '@angular/core';
import { HasUnsavedChanges, warnBeforeUnload } from '../../../core/guards/unsaved-changes.guard';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { EditorModule } from '@openng/optimus-ui/editor';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { PasswordModule } from '@openng/optimus-ui/password';
import { DividerModule } from '@openng/optimus-ui/divider';
import { TabsModule } from '@openng/optimus-ui/tabs';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { GlobalSettingsService } from '../services/global-settings.service';
import { LanguageService } from '../../../core/services/language.service';
import { MultiSelectModule } from '@openng/optimus-ui/multiselect';
import { ToggleSwitchModule } from '@openng/optimus-ui/toggleswitch';
import { TextareaModule } from '@openng/optimus-ui/textarea';
import { SelectButtonModule } from '@openng/optimus-ui/selectbutton';
import { RoleService } from '../../admin/services/role.service';
import { Role } from '../../../core/models/role.model';
import { finalize, forkJoin, of, catchError, map } from 'rxjs';
import { APP_FEATURES, AppFeature, DISABLED_FEATURES_SETTING, parseDisabledFeatures } from '../../../core/services/feature-switches';
import { AuthService } from '../../../core/auth/auth.service';
import { SCREENSAVER_BOUNCING_LOGO_SETTING, SCREENSAVER_LIVE_DISPLAY_SETTING, settingIsOn } from '../../leaderboard/live-display/screensaver-settings';
import { CHRISTMAS_THEME_SETTING, ChristmasThemeMode, FestiveService, parseChristmasThemeMode } from '../../../core/services/festive.service';

type SettingsForm = AdminGlobalSettingsComponent['globalSettingsForm'];
type FormControlName = keyof SettingsForm['controls'];
type FormValue = ReturnType<SettingsForm['getRawValue']>;

type SettingsSectionId = 'general' | 'features' | 'orders' | 'integrations' | 'security' | 'privacy';

interface SettingsSection {
  id: SettingsSectionId;
  label: 'gs_tab_general' | 'gs_tab_features' | 'gs_tab_orders' | 'gs_tab_integrations' | 'gs_tab_security' | 'gs_tab_privacy';
  icon: string;
  controls: readonly FormControlName[];
}

@Component({
  selector: 'app-admin-global-settings',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    TabsModule,
    EditorModule,
    ButtonModule,
    CardModule,
    InputTextModule,
    PasswordModule,
    DividerModule,
    MultiSelectModule,
    ToggleSwitchModule,
    TextareaModule,
    SelectButtonModule
  ],
  template: `
    <div class="flex flex-col gap-4 max-w-4xl mx-auto pb-12">
      <h1 class="text-2xl font-bold m-0 text-surface-900 dark:text-surface-0">{{ ls.t().global_settings_admin }}</h1>

      <form [formGroup]="globalSettingsForm" (ngSubmit)="save()" class="flex flex-col gap-4">
        <p-tabs [value]="activeTab()" (valueChange)="selectTab($event)" scrollable>
          <p-tablist [attr.aria-label]="ls.t().gs_sections">
            @for (section of sections; track section.id) {
              <p-tab [value]="section.id" class="flex items-center gap-2">
                <i [class]="section.icon" aria-hidden="true"></i>
                <span>{{ ls.t()[section.label] }}</span>
                @if (sectionInvalid(section.id)) {
                  <i class="pi pi-exclamation-circle text-red-500 text-sm" [attr.title]="ls.t().gs_section_invalid"></i>
                  <span class="sr-only">({{ ls.t().gs_section_invalid }})</span>
                } @else if (sectionDirty(section.id)) {
                  <span class="section-dot w-2 h-2 rounded-full bg-primary" [attr.title]="ls.t().gs_section_unsaved"></span>
                  <span class="sr-only">({{ ls.t().gs_section_unsaved }})</span>
                }
              </p-tab>
            }
          </p-tablist>

          <p-tabpanels class="!px-0">
            <!-- Algemeen -->
            <p-tabpanel value="general">
              <div class="flex flex-col gap-4">
                <p-card [header]="ls.t().whats_new_settings_section_title" [subheader]="ls.t().whats_new_settings_section_desc">
                  <p-editor formControlName="whatsNewContent" [style]="{ height: '320px' }">
                    <ng-template #header>
                      <span class="ql-formats">
                        <button type="button" class="ql-bold" [attr.aria-label]="ls.t().editor_bold"></button>
                        <button type="button" class="ql-italic" [attr.aria-label]="ls.t().editor_italic"></button>
                        <button type="button" class="ql-underline" [attr.aria-label]="ls.t().editor_underline"></button>
                      </span>
                      <span class="ql-formats">
                        <button type="button" class="ql-list" value="ordered" [attr.aria-label]="ls.t().editor_ordered_list"></button>
                        <button type="button" class="ql-list" value="bullet" [attr.aria-label]="ls.t().editor_bullet_list"></button>
                      </span>
                      <span class="ql-formats">
                        <button type="button" class="ql-link" [attr.aria-label]="ls.t().editor_link"></button>
                      </span>
                    </ng-template>
                  </p-editor>
                </p-card>

                <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
                  <p-card [header]="ls.t().gs_quotes_title" [subheader]="ls.t().gs_quotes_desc">
                    <div class="flex flex-col gap-2">
                      <label for="quotesRoles" class="font-bold">{{ ls.t().gs_quotes_roles }}</label>
                      <p-multiselect inputId="quotesRoles" formControlName="quotesAllowedRoles" [options]="availableRoles()"
                                     optionLabel="name" optionValue="name" [placeholder]="ls.t().gs_quotes_roles_placeholder"
                                     display="chip" class="w-full" />
                      <small class="text-surface-500">{{ ls.t().gs_quotes_roles_help }}</small>
                    </div>
                  </p-card>

                  <!-- Jaaroverzicht: the day members can open it (for 60 days) -->
                  <p-card [header]="ls.t().gs_yir_title" [subheader]="ls.t().gs_yir_desc">
                    <div class="flex flex-col gap-2">
                      <label for="yearInReviewLiveOn" class="font-bold">{{ ls.t().gs_yir_live_on }}</label>
                      <input pInputText type="date" id="yearInReviewLiveOn" formControlName="yearInReviewLiveOn"
                             aria-describedby="yearInReviewLiveOnHelp" class="w-full md:w-56"
                             [attr.aria-invalid]="globalSettingsForm.controls.yearInReviewLiveOn.invalid" />
                      <small id="yearInReviewLiveOnHelp" class="text-surface-500">{{ ls.t().gs_yir_live_on_help }}</small>
                      <a routerLink="/jaaroverzicht" class="text-primary text-sm font-medium">{{ ls.t().gs_yir_preview }}</a>
                    </div>
                  </p-card>

                  <!-- The Christmas look (FestiveService): automatic in the season, always or never -->
                  <p-card [header]="ls.t().christmas_theme_title" [subheader]="ls.t().christmas_theme_desc">
                    <div class="flex flex-col gap-2">
                      <span id="christmasThemeLabel" class="font-bold">{{ ls.t().christmas_theme_label }}</span>
                      <p-selectbutton formControlName="christmasTheme" [options]="christmasThemeOptions" optionLabel="label" optionValue="value"
                                      [allowEmpty]="false" ariaLabelledBy="christmasThemeLabel" class="w-fit" />
                      <small class="text-surface-500">{{ ls.t().christmas_theme_help }}</small>
                    </div>
                  </p-card>

                  <!-- The kiosk screensaver (live display ?kiosk=1 / ?screensaver=1): the display itself and the bouncing logo -->
                  <p-card [header]="ls.t().gs_screensaver_title" [subheader]="ls.t().gs_screensaver_desc">
                    <div class="flex flex-col gap-4">
                      <div class="flex items-start gap-3">
                        <p-toggleswitch inputId="kioskScreensaverLiveDisplay" formControlName="kioskScreensaverLiveDisplay" class="shrink-0" />
                        <div class="flex flex-col gap-1">
                          <label id="kioskScreensaverLiveDisplayLabel" for="kioskScreensaverLiveDisplay" class="font-bold">{{ ls.t().gs_screensaver_live_display }}</label>
                          <small class="text-surface-500">{{ ls.t().gs_screensaver_live_display_help }}</small>
                        </div>
                      </div>
                      <div class="flex items-start gap-3">
                        <p-toggleswitch inputId="kioskScreensaverBouncingLogo" formControlName="kioskScreensaverBouncingLogo" class="shrink-0" />
                        <div class="flex flex-col gap-1">
                          <label id="kioskScreensaverBouncingLogoLabel" for="kioskScreensaverBouncingLogo" class="font-bold">{{ ls.t().gs_screensaver_bouncing_logo }}</label>
                          <small class="text-surface-500">{{ ls.t().gs_screensaver_bouncing_logo_help }}</small>
                        </div>
                      </div>
                    </div>
                  </p-card>

                  <!-- "Ontdek SSSKL": show the page once more to everyone -->
                  <p-card [header]="ls.t().discover_reset_title" [subheader]="ls.t().discover_reset_desc">
                    <p-button type="button" icon="pi pi-refresh" severity="secondary" [label]="ls.t().discover_reset_button"
                              [loading]="resettingDiscover()" (onClick)="confirmResetDiscover()" />
                  </p-card>
                </div>
              </div>
            </p-tabpanel>

            <!-- Bestellingen en saldo -->
            <p-tabpanel value="orders">
              <div class="flex flex-col gap-4">
                <p-card [header]="ls.t().gs_orders_title" [subheader]="ls.t().gs_orders_desc">
                  <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
                    <div class="flex flex-col gap-2">
                      <label for="minimumSaldo" class="font-bold">{{ ls.t().minimum_saldo }}</label>
                      <input pInputText id="minimumSaldo" formControlName="minimumSaldo" inputmode="decimal" placeholder="-10,00"
                             aria-describedby="minimumSaldoHelp" class="w-full md:w-48"
                             [attr.aria-invalid]="globalSettingsForm.controls.minimumSaldo.invalid" />
                      <small id="minimumSaldoHelp" class="text-surface-500">{{ ls.t().minimum_saldo_help }}</small>
                    </div>
                    <div class="flex flex-col gap-2">
                      <label for="orderSelfDeleteHours" class="font-bold">{{ ls.t().order_self_delete_hours }}</label>
                      <input pInputText id="orderSelfDeleteHours" formControlName="orderSelfDeleteHours" inputmode="numeric" placeholder="24"
                             aria-describedby="orderSelfDeleteHoursHelp" class="w-full md:w-48"
                             [attr.aria-invalid]="globalSettingsForm.controls.orderSelfDeleteHours.invalid" />
                      <small id="orderSelfDeleteHoursHelp" class="text-surface-500">{{ ls.t().order_self_delete_hours_help }}</small>
                    </div>
                  </div>
                </p-card>

                <p-card [header]="ls.t().gs_saldo_alerts_title" [subheader]="ls.t().gs_saldo_alerts_desc">
                  <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
                    <div class="flex flex-col gap-2">
                      <label for="lowBalanceThreshold" class="font-bold">{{ ls.t().low_balance_threshold }}</label>
                      <input pInputText id="lowBalanceThreshold" formControlName="lowBalanceThreshold" inputmode="decimal" placeholder="5,00"
                             aria-describedby="lowBalanceThresholdHelp" class="w-full md:w-48"
                             [attr.aria-invalid]="globalSettingsForm.controls.lowBalanceThreshold.invalid" />
                      <small id="lowBalanceThresholdHelp" class="text-surface-500">{{ ls.t().low_balance_threshold_help }}</small>
                    </div>
                    <div class="flex flex-col gap-2">
                      <label for="saldoReminderThreshold" class="font-bold">{{ ls.t().saldo_reminder_threshold }}</label>
                      <input pInputText id="saldoReminderThreshold" formControlName="saldoReminderThreshold" inputmode="decimal" placeholder="0,00"
                             aria-describedby="saldoReminderThresholdHelp" class="w-full md:w-48"
                             [attr.aria-invalid]="globalSettingsForm.controls.saldoReminderThreshold.invalid" />
                      <small id="saldoReminderThresholdHelp" class="text-surface-500">{{ ls.t().saldo_reminder_threshold_help }}</small>
                    </div>
                    <div class="flex flex-col gap-2">
                      <label for="largeTopUpAlertThreshold" class="font-bold">{{ ls.t().large_top_up_alert_threshold }}</label>
                      <input pInputText id="largeTopUpAlertThreshold" formControlName="largeTopUpAlertThreshold" inputmode="decimal" placeholder="100"
                             aria-describedby="largeTopUpAlertThresholdHelp" class="w-full md:w-48"
                             [attr.aria-invalid]="globalSettingsForm.controls.largeTopUpAlertThreshold.invalid" />
                      <small id="largeTopUpAlertThresholdHelp" class="text-surface-500">{{ ls.t().large_top_up_alert_threshold_help }}</small>
                    </div>
                  </div>
                </p-card>
                <!-- "Zo waardeer je op" on Mijn saldo (GET v1/topup/instructions) -->
                <p-card [header]="ls.t().gs_topup_title" [subheader]="ls.t().gs_topup_desc">
                  <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
                    <div class="flex flex-col gap-2 md:col-span-2">
                      <label for="topUpInstructions" class="font-bold">{{ ls.t().gs_topup_text }}</label>
                      <textarea pTextarea id="topUpInstructions" formControlName="topUpInstructions" [rows]="3" [autoResize]="true" maxlength="1000"
                                aria-describedby="topUpInstructionsHelp" class="w-full"></textarea>
                      <small id="topUpInstructionsHelp" class="text-surface-500">{{ ls.t().gs_topup_text_help }}</small>
                    </div>
                    <div class="flex flex-col gap-2">
                      <label for="topUpIban" class="font-bold">{{ ls.t().topup_iban }}</label>
                      <input pInputText id="topUpIban" formControlName="topUpIban" placeholder="NL00 BANK 0123 4567 89" autocomplete="off" class="w-full"
                             [attr.aria-invalid]="globalSettingsForm.controls.topUpIban.invalid" aria-describedby="topUpIbanHelp" />
                      <small id="topUpIbanHelp" class="text-surface-500">{{ ls.t().gs_topup_iban_help }}</small>
                    </div>
                    <div class="flex flex-col gap-2">
                      <label for="topUpAccountName" class="font-bold">{{ ls.t().topup_account_name }}</label>
                      <input pInputText id="topUpAccountName" formControlName="topUpAccountName" class="w-full" />
                    </div>
                    <div class="flex flex-col gap-2">
                      <label for="topUpPaymentLink" class="font-bold">{{ ls.t().gs_topup_link }}</label>
                      <input pInputText id="topUpPaymentLink" formControlName="topUpPaymentLink" type="url" inputmode="url" placeholder="https://bunq.me/..." class="w-full"
                             [attr.aria-invalid]="globalSettingsForm.controls.topUpPaymentLink.invalid" aria-describedby="topUpPaymentLinkHelp" />
                      <small id="topUpPaymentLinkHelp" class="text-surface-500">{{ ls.t().gs_topup_link_help }}</small>
                    </div>
                    <div class="flex items-center gap-3 self-end">
                      <p-toggleswitch inputId="topUpShowQr" formControlName="topUpShowQr" />
                      <label for="topUpShowQr" class="font-bold">{{ ls.t().gs_topup_qr }}</label>
                    </div>
                  </div>
                </p-card>
              </div>
            </p-tabpanel>

            <!-- Koppelingen -->
            <p-tabpanel value="integrations">
              <div class="flex flex-col gap-4">
                <p-card [header]="ls.t().gs_maps_title" [subheader]="ls.t().gs_maps_desc">
                  <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
                    <div class="flex flex-col gap-2">
                      <label for="googleMapsApiKey" class="font-bold">{{ ls.t().gs_maps_key }}</label>
                      <p-password inputId="googleMapsApiKey" formControlName="googleMapsApiKey" [toggleMask]="true" [feedback]="false"
                                  class="w-full" inputStyleClass="w-full" placeholder="AIza..." />
                      <small class="text-surface-500">{{ ls.t().gs_maps_key_help }}</small>
                    </div>
                    <div class="flex flex-col gap-2">
                      <label for="googleMapsMapId" class="font-bold">{{ ls.t().gs_maps_id }}</label>
                      <input pInputText id="googleMapsMapId" formControlName="googleMapsMapId" class="w-full" placeholder="8e0a97..." />
                      <small class="text-surface-500">{{ ls.t().gs_maps_id_help }}</small>
                    </div>
                  </div>
                </p-card>

                <p-card [header]="ls.t().gs_email_title" [subheader]="ls.t().gs_email_desc">
                  <div class="flex flex-col gap-4">
                    <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
                      <div class="flex flex-col gap-2">
                        <label for="emailSmtpServer" class="font-bold">{{ ls.t().gs_email_server }}</label>
                        <input pInputText id="emailSmtpServer" formControlName="emailSmtpServer" placeholder="smtp.gmail.com" />
                      </div>
                      <div class="flex flex-col gap-2">
                        <label for="emailSmtpPort" class="font-bold">{{ ls.t().gs_email_port }}</label>
                        <input pInputText id="emailSmtpPort" formControlName="emailSmtpPort" inputmode="numeric" placeholder="587" />
                      </div>
                      <div class="flex flex-col gap-2">
                        <label for="emailSmtpUsername" class="font-bold">{{ ls.t().gs_email_username }}</label>
                        <input pInputText id="emailSmtpUsername" formControlName="emailSmtpUsername" placeholder="info@domain.com" />
                      </div>
                      <div class="flex flex-col gap-2">
                        <label for="emailSmtpPassword" class="font-bold">{{ ls.t().gs_email_password }}</label>
                        <p-password inputId="emailSmtpPassword" formControlName="emailSmtpPassword" [toggleMask]="true" [feedback]="false"
                                    class="w-full" inputStyleClass="w-full"
                                    [placeholder]="passwordIsSet() ? ls.t().gs_secret_set_placeholder : ls.t().gs_email_password_placeholder" />
                        @if (passwordIsSet() && !globalSettingsForm.controls.emailSmtpPassword.dirty) {
                          <small class="text-emerald-600 flex items-center gap-1"><i class="pi pi-lock" aria-hidden="true"></i> {{ ls.t().gs_password_set }}</small>
                        }
                      </div>
                      <div class="flex flex-col gap-2">
                        <label for="emailSenderEmail" class="font-bold">{{ ls.t().gs_email_sender_email }}</label>
                        <input pInputText id="emailSenderEmail" formControlName="emailSenderEmail" placeholder="no-reply@domain.com" />
                      </div>
                      <div class="flex flex-col gap-2">
                        <label for="emailSenderName" class="font-bold">{{ ls.t().gs_email_sender_name }}</label>
                        <input pInputText id="emailSenderName" formControlName="emailSenderName" placeholder="Scouting Wilo" />
                      </div>
                    </div>

                    <p-divider />

                    <div class="flex flex-wrap items-center justify-between gap-3">
                      <span class="text-surface-600 dark:text-surface-300 text-sm">{{ ls.t().gs_email_test_hint }}</span>
                      <p-button type="button" [label]="ls.t().gs_email_test" icon="pi pi-envelope" severity="secondary"
                                (onClick)="testEmail()" [loading]="sendingTestEmail()" />
                    </div>
                  </div>
                </p-card>
              </div>
            </p-tabpanel>

            <!-- Beveiliging -->
            <p-tabpanel value="security">
              <p-card [header]="ls.t().gs_turnstile_title" [subheader]="ls.t().gs_turnstile_desc">
                <div class="flex flex-col gap-4">
                  <div class="flex items-center gap-3">
                    <p-toggleswitch inputId="turnstileEnabled" formControlName="turnstileEnabled" />
                    <label for="turnstileEnabled" class="font-bold">{{ ls.t().gs_turnstile_enabled }}</label>
                  </div>
                  <small class="text-surface-500">{{ ls.t().gs_turnstile_enabled_help }}</small>

                  <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
                    <div class="flex flex-col gap-2">
                      <label for="turnstileSiteKey" class="font-bold">{{ ls.t().gs_turnstile_site_key }}</label>
                      <input pInputText id="turnstileSiteKey" formControlName="turnstileSiteKey" placeholder="0x4AAAAAAA..." />
                    </div>
                    <div class="flex flex-col gap-2">
                      <label for="turnstileSecretKey" class="font-bold">{{ ls.t().gs_turnstile_secret }}</label>
                      <p-password inputId="turnstileSecretKey" formControlName="turnstileSecretKey" [toggleMask]="true" [feedback]="false"
                                  class="w-full" inputStyleClass="w-full"
                                  [placeholder]="turnstileSecretIsSet() ? ls.t().gs_secret_set_placeholder : '0x4AAAAAAA...'" />
                      @if (turnstileSecretIsSet() && !globalSettingsForm.controls.turnstileSecretKey.dirty) {
                        <small class="text-emerald-600 flex items-center gap-1"><i class="pi pi-lock" aria-hidden="true"></i> {{ ls.t().gs_key_set }}</small>
                      }
                    </div>
                  </div>

                  <div class="flex flex-col gap-2">
                    <label for="turnstileAllowedHostnames" class="font-bold">{{ ls.t().gs_turnstile_hosts }}</label>
                    <input pInputText id="turnstileAllowedHostnames" formControlName="turnstileAllowedHostnames" placeholder="ssskl.scoutingwilo.nl" />
                    <small class="text-surface-500">{{ ls.t().gs_turnstile_hosts_help }}</small>
                  </div>
                </div>
              </p-card>
            </p-tabpanel>

            <!-- Functies: switch main features off for everyone (DisabledFeatures) -->
            <p-tabpanel value="features">
              <p-card [header]="ls.t().gs_features_title" [subheader]="ls.t().gs_features_desc">
                <ul class="feature-list list-none m-0 p-0" formGroupName="enabledFeatures">
                  @for (feature of featureFields; track feature.id) {
                    <li class="flex items-start justify-between gap-4 py-3">
                      <div class="flex items-start gap-3 min-w-0">
                        <i [class]="'pi ' + feature.icon + ' text-primary mt-1'" aria-hidden="true"></i>
                        <div class="flex flex-col gap-1 min-w-0">
                          <label [for]="'feature-' + feature.id" class="font-bold">{{ ls.t()[feature.label] }}</label>
                          <small [id]="'feature-' + feature.id + '-help'" class="text-surface-500">{{ ls.t()[feature.help] }}</small>
                        </div>
                      </div>
                      <p-toggleswitch [inputId]="'feature-' + feature.id" [formControlName]="feature.id" class="shrink-0" />
                    </li>
                  }
                </ul>
                <p class="text-sm text-surface-500 mt-3 mb-0"><i class="pi pi-info-circle mr-1" aria-hidden="true"></i>{{ ls.t().gs_features_note }}</p>
              </p-card>
            </p-tabpanel>

            <!-- Privacy -->
            <p-tabpanel value="privacy">
              <p-card [header]="ls.t().retention_settings_title" [subheader]="ls.t().retention_settings_desc">
                <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
                  @for (field of retentionFields; track field.control) {
                    <div class="flex flex-col gap-2">
                      <label [for]="field.control" class="font-bold">{{ ls.t()[field.label] }}</label>
                      <input pInputText [id]="field.control" [formControlName]="field.control" inputmode="numeric" [placeholder]="field.placeholder"
                             [attr.aria-describedby]="field.control + 'Help'" class="w-full md:w-48"
                             [attr.aria-invalid]="globalSettingsForm.controls[field.control].invalid" />
                      <small [id]="field.control + 'Help'" class="text-surface-500">{{ ls.t()[field.help] }}</small>
                    </div>
                  }
                </div>
              </p-card>
            </p-tabpanel>
          </p-tabpanels>
        </p-tabs>

        <!-- One save bar for every section, shown once something changed: changes in other tabs are kept until saved. -->
        @if (dirtyCount() > 0 || globalSettingsForm.invalid) {
        <div class="save-bar sticky bottom-4 z-10 flex flex-wrap items-center justify-end gap-3 rounded-xl border border-surface-200 dark:border-surface-700 bg-surface-0 dark:bg-surface-900 shadow-md px-4 py-3"
             role="status">
          <span class="text-sm mr-auto" [class.text-red-600]="globalSettingsForm.invalid" [class.text-surface-600]="!globalSettingsForm.invalid">
            @if (globalSettingsForm.invalid) {
              <i class="pi pi-exclamation-circle mr-1" aria-hidden="true"></i>{{ ls.t().gs_invalid }}
            } @else if (dirtyCount() > 0) {
              {{ ls.translate('gs_unsaved_count', { count: dirtyCount() }) }}
            }
          </span>
          @if (dirtyCount() > 0) {
            <p-button type="button" [label]="ls.t().gs_discard" icon="pi pi-undo" severity="secondary" [text]="true" (onClick)="discard()" />
          }
          <p-button [label]="ls.t().save" icon="pi pi-check" type="submit" [loading]="saving()"
                    [disabled]="globalSettingsForm.invalid || !globalSettingsForm.dirty" />
        </div>
        }
      </form>
    </div>
  `,
  styles: [],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:beforeunload)': 'onBeforeUnload($event)' },
})
export default class AdminGlobalSettingsComponent implements OnInit, HasUnsavedChanges {
  /** The page's tabs, each with the form controls it shows (for the unsaved and invalid markers). */
  readonly sections: readonly SettingsSection[] = [
    { id: 'general', label: 'gs_tab_general', icon: 'pi pi-sliders-h', controls: ['whatsNewContent', 'quotesAllowedRoles', 'yearInReviewLiveOn', 'christmasTheme',
        'kioskScreensaverLiveDisplay', 'kioskScreensaverBouncingLogo'] },
    { id: 'features', label: 'gs_tab_features', icon: 'pi pi-th-large', controls: ['enabledFeatures'] },
    { id: 'orders', label: 'gs_tab_orders', icon: 'pi pi-wallet',
      controls: ['minimumSaldo', 'orderSelfDeleteHours', 'lowBalanceThreshold', 'saldoReminderThreshold', 'largeTopUpAlertThreshold',
        'topUpInstructions', 'topUpIban', 'topUpAccountName', 'topUpPaymentLink', 'topUpShowQr'] },
    { id: 'integrations', label: 'gs_tab_integrations', icon: 'pi pi-link',
      controls: ['googleMapsApiKey', 'googleMapsMapId', 'emailSmtpServer', 'emailSmtpPort', 'emailSmtpUsername', 'emailSmtpPassword', 'emailSenderEmail', 'emailSenderName'] },
    { id: 'security', label: 'gs_tab_security', icon: 'pi pi-shield',
      controls: ['turnstileEnabled', 'turnstileSiteKey', 'turnstileSecretKey', 'turnstileAllowedHostnames'] },
    { id: 'privacy', label: 'gs_tab_privacy', icon: 'pi pi-eye-slash',
      controls: ['retentionNotificationsDays', 'retentionAuditDays', 'retentionPushTokensDays', 'retentionUnconfirmedAccountDays', 'retentionEventPhotosDays', 'eventPhotosMaxPerEvent'] }
  ];

  /** The switches on the Functies tab, in the API's order (`AppFeatures`). */
  readonly featureFields: readonly { id: AppFeature; icon: string; label: `gs_feature_${AppFeature}`; help: `gs_feature_${AppFeature}_help` }[] =
    APP_FEATURES.map(id => ({ id, icon: AdminGlobalSettingsComponent.featureIcons[id], label: `gs_feature_${id}` as const, help: `gs_feature_${id}_help` as const }));

  private static readonly featureIcons: Record<AppFeature, string> = {
    quotes: 'pi-comment', events: 'pi-calendar', eventPolls: 'pi-check-square', saldoTransfers: 'pi-send',
    achievements: 'pi-verified', yearInReview: 'pi-star', chooser: 'pi-bullseye', productWishes: 'pi-lightbulb', giftDraws: 'pi-gift'
  };

  readonly retentionFields = [
    { control: 'retentionNotificationsDays', label: 'retention_notifications_days', help: 'retention_notifications_days_help', placeholder: '180' },
    { control: 'retentionAuditDays', label: 'retention_audit_days', help: 'retention_audit_days_help', placeholder: '730' },
    { control: 'retentionPushTokensDays', label: 'retention_push_tokens_days', help: 'retention_push_tokens_days_help', placeholder: '180' },
    { control: 'retentionUnconfirmedAccountDays', label: 'retention_unconfirmed_days', help: 'retention_unconfirmed_days_help', placeholder: '7' },
    { control: 'retentionEventPhotosDays', label: 'retention_event_photos_days', help: 'retention_event_photos_days_help', placeholder: '0' },
    { control: 'eventPhotosMaxPerEvent', label: 'event_photos_max', help: 'event_photos_max_help', placeholder: '100' }
  ] as const;

  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);

  /** The open tab, kept in ?tab= so a reload or a shared link opens the same section. */
  readonly activeTab = signal<SettingsSectionId>('general');

  /** The form as it was loaded, for "Wijzigingen ongedaan maken". */
  private loaded: Partial<FormValue> = {};

  /** Bumped on every form change so the OnPush template recomputes the markers. */
  readonly formVersion = signal(0);

  private readonly host = inject(ElementRef<HTMLElement>);

  constructor() {
    // A tab opened from ?tab= may sit outside the scrolled tab list on a phone: bring it into view.
    afterNextRender(() => {
      const active = (this.host.nativeElement as HTMLElement).querySelector('[role="tab"][aria-selected="true"]');
      active?.scrollIntoView?.({ block: 'nearest', inline: 'center' });
    });
  }

  /** Form control → GlobalSettings key. */
  private static readonly settingKeys = {
    whatsNewContent: 'WhatsNewContent',
    googleMapsApiKey: 'GoogleMapsApiKey',
    googleMapsMapId: 'GoogleMapsMapId',
    quotesAllowedRoles: 'QuotesFeatureAllowedRoles',
    yearInReviewLiveOn: 'YearInReviewLiveOn',
    emailSmtpServer: 'EmailSmtpServer',
    emailSmtpPort: 'EmailSmtpPort',
    emailSmtpUsername: 'EmailSmtpUsername',
    emailSmtpPassword: 'EmailSmtpPassword',
    emailSenderEmail: 'EmailSenderEmail',
    emailSenderName: 'EmailSenderName',
    turnstileEnabled: 'TurnstileEnabled',
    turnstileSiteKey: 'TurnstileSiteKey',
    turnstileSecretKey: 'TurnstileSecretKey',
    turnstileAllowedHostnames: 'TurnstileAllowedHostnames',
    lowBalanceThreshold: 'LowBalanceThreshold',
    saldoReminderThreshold: 'SaldoReminderThreshold',
    largeTopUpAlertThreshold: 'LargeTopUpAlertThreshold',
    minimumSaldo: 'MinimumSaldo',
    orderSelfDeleteHours: 'OrderSelfDeleteHours',
    topUpInstructions: 'TopUpInstructions',
    topUpIban: 'TopUpIban',
    topUpAccountName: 'TopUpAccountName',
    topUpPaymentLink: 'TopUpPaymentLink',
    topUpShowQr: 'TopUpShowQr',
    retentionNotificationsDays: 'RetentionNotificationsDays',
    retentionAuditDays: 'RetentionAuditDays',
    retentionPushTokensDays: 'RetentionPushTokensDays',
    retentionUnconfirmedAccountDays: 'RetentionUnconfirmedAccountDays',
    retentionEventPhotosDays: 'RetentionEventPhotosDays',
    eventPhotosMaxPerEvent: 'EventPhotosMaxPerEvent',
    christmasTheme: CHRISTMAS_THEME_SETTING,
    kioskScreensaverLiveDisplay: SCREENSAVER_LIVE_DISPLAY_SETTING,
    kioskScreensaverBouncingLogo: SCREENSAVER_BOUNCING_LOGO_SETTING,
    enabledFeatures: DISABLED_FEATURES_SETTING
  } as const;

  /** Euro amounts such as "5", "-20" or "2,50". */
  private static readonly moneyPattern = /^\s*-?\d+([.,]\d{1,2})?\s*$/;

  /** A day (yyyy-MM-dd, what a date input gives) or empty. */
  private static readonly dayPattern = /^(\d{4}-\d{2}-\d{2})?$/;

  /** Empty or an https link: the API leaves other links out. */
  private static readonly httpsPattern = /^(\s*https:\/\/\S+\s*)?$/i;

  /** Empty or something shaped like an IBAN: two letters, two digits, then 8 to 30 letters or digits (spaces allowed). */
  private static readonly ibanPattern = /^(\s*[a-z]{2}\s*\d{2}(\s*[a-z0-9]){8,30}\s*)?$/i;

  /**
   * Settings are stored HTML-sanitized, which turns "&" into "&amp;": show plain-text settings as typed again.
   * Parsed as an inert document, so nothing in it runs.
   */
  private static decodeText(value: string): string {
    if (!value.includes('&')) return value;
    return new DOMParser().parseFromString(value, 'text/html').documentElement.textContent ?? value;
  }

  /** Whole hours such as "0" or "24". */
  private static readonly hoursPattern = /^\s*\d{1,4}\s*$/;

  /** Whole days such as "0" (keep forever) or "730". */
  private static readonly daysPattern = /^\s*\d{1,5}\s*$/;

  private static readonly writeOnly = new Set<string>(['emailSmtpPassword', 'turnstileSecretKey']);

  private static serialize(value: string | boolean | string[] | Partial<Record<AppFeature, boolean>>): string {
    if (Array.isArray(value)) return value.join(',');
    // The Functies switches: store the features that are off.
    if (typeof value === 'object') return APP_FEATURES.filter(feature => value[feature] === false).join(',');
    return String(value);
  }

  /** The Functies switches for a stored DisabledFeatures value. */
  private static enabledFeatures(value: string): Record<AppFeature, boolean> {
    const disabled = parseDisabledFeatures(value);
    return Object.fromEntries(APP_FEATURES.map(feature => [feature, !disabled.includes(feature)])) as Record<AppFeature, boolean>;
  }

  private readonly settingsService = inject(GlobalSettingsService);
  private readonly auth = inject(AuthService);
  private readonly fb = inject(FormBuilder);
  private readonly messageService = inject(MessageService);
  private readonly confirmationService = inject(ConfirmationService);
  readonly resettingDiscover = signal(false);
  ls = inject(LanguageService);
  private readonly festive = inject(FestiveService);

  saving = signal<boolean>(false);
  sendingTestEmail = signal<boolean>(false);
  passwordIsSet = signal<boolean>(false);
  turnstileSecretIsSet = signal<boolean>(false);

  globalSettingsForm = this.fb.nonNullable.group({
    whatsNewContent: ['', Validators.required],
    googleMapsApiKey: [''],
    googleMapsMapId: [''],
    quotesAllowedRoles: [[] as string[]],
    yearInReviewLiveOn: ['', Validators.pattern(AdminGlobalSettingsComponent.dayPattern)],
    emailSmtpServer: [''],
    emailSmtpPort: [''],
    emailSmtpUsername: [''],
    emailSmtpPassword: [''],
    emailSenderEmail: [''],
    emailSenderName: [''],
    turnstileEnabled: [false],
    turnstileSiteKey: [''],
    turnstileSecretKey: [''],
    turnstileAllowedHostnames: [''],
    lowBalanceThreshold: ['', Validators.pattern(AdminGlobalSettingsComponent.moneyPattern)],
    saldoReminderThreshold: ['', Validators.pattern(AdminGlobalSettingsComponent.moneyPattern)],
    largeTopUpAlertThreshold: ['', Validators.pattern(AdminGlobalSettingsComponent.moneyPattern)],
    minimumSaldo: ['', Validators.pattern(AdminGlobalSettingsComponent.moneyPattern)],
    orderSelfDeleteHours: ['', Validators.pattern(AdminGlobalSettingsComponent.hoursPattern)],
    topUpInstructions: ['', Validators.maxLength(1000)],
    topUpIban: ['', Validators.pattern(AdminGlobalSettingsComponent.ibanPattern)],
    topUpAccountName: [''],
    topUpPaymentLink: ['', Validators.pattern(AdminGlobalSettingsComponent.httpsPattern)],
    topUpShowQr: [false],
    retentionNotificationsDays: ['', Validators.pattern(AdminGlobalSettingsComponent.daysPattern)],
    retentionAuditDays: ['', Validators.pattern(AdminGlobalSettingsComponent.daysPattern)],
    retentionPushTokensDays: ['', Validators.pattern(AdminGlobalSettingsComponent.daysPattern)],
    retentionUnconfirmedAccountDays: ['', Validators.pattern(AdminGlobalSettingsComponent.daysPattern)],
    retentionEventPhotosDays: ['', Validators.pattern(AdminGlobalSettingsComponent.daysPattern)],
    eventPhotosMaxPerEvent: ['', Validators.pattern(/^\s*\d{1,4}\s*$/)],
    christmasTheme: ['auto' as ChristmasThemeMode],
    kioskScreensaverLiveDisplay: [true],
    kioskScreensaverBouncingLogo: [true],
    // On (true) unless listed in DisabledFeatures.
    enabledFeatures: this.fb.nonNullable.group(
      Object.fromEntries(APP_FEATURES.map(feature => [feature, true])) as Record<AppFeature, boolean>)
  });

  readonly christmasThemeOptions: { label: string; value: ChristmasThemeMode }[] = [
    { label: this.ls.t().christmas_theme_auto, value: 'auto' },
    { label: this.ls.t().christmas_theme_on, value: 'on' },
    { label: this.ls.t().christmas_theme_off, value: 'off' }
  ];

  availableRoles = signal<Role[]>([]);
  private readonly roleService = inject(RoleService);

  ngOnInit(): void {
    const tab = this.route.snapshot.queryParamMap.get('tab');
    if (this.sections.some(section => section.id === tab)) this.activeTab.set(tab as SettingsSectionId);
    this.globalSettingsForm.events.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.formVersion.update(v => v + 1));
    this.loadContent();
    this.loadRoles();
  }

  selectTab(value: string | number | undefined): void {
    const id = this.sections.find(section => section.id === value)?.id;
    if (!id || id === this.activeTab()) return;
    this.activeTab.set(id);
    void this.router.navigate([], { relativeTo: this.route, queryParams: { tab: id }, queryParamsHandling: 'merge', replaceUrl: true });
  }

  private controlsOf(id: SettingsSectionId) {
    const names = this.sections.find(section => section.id === id)?.controls ?? [];
    return names.map(name => this.globalSettingsForm.controls[name]);
  }

  sectionDirty(id: SettingsSectionId): boolean {
    this.formVersion();
    return this.controlsOf(id).some(control => control.dirty);
  }

  sectionInvalid(id: SettingsSectionId): boolean {
    this.formVersion();
    return this.controlsOf(id).some(control => control.invalid);
  }

  /** Changed fields across every tab. */
  dirtyCount(): number {
    this.formVersion();
    return Object.values(this.globalSettingsForm.controls).filter(control => control.dirty).length;
  }

  hasUnsavedChanges(): boolean {
    return this.globalSettingsForm.dirty;
  }

  onBeforeUnload(event: BeforeUnloadEvent): void {
    warnBeforeUnload(event, this.hasUnsavedChanges());
  }

  /** Puts every field back to what was loaded (secrets back to empty). */
  discard(): void {
    this.globalSettingsForm.reset({ ...this.globalSettingsForm.getRawValue(), ...this.loaded, emailSmtpPassword: '', turnstileSecretKey: '' });
    this.globalSettingsForm.markAsPristine();
  }

  loadRoles(): void {
    this.roleService.getAllRoles().subscribe({
      next: (roles) => this.availableRoles.set(roles),
      error: () => console.error('Failed to load roles')
    });
  }

  loadContent(): void {
    const get = (key: string) => this.settingsService.getSetting(key).pipe(
      map(setting => setting ?? { value: '' }),
      catchError(() => of({ value: '' })));
    forkJoin({
      whatsNew: get('WhatsNewContent'),
      mapsKey: get('GoogleMapsApiKey'),
      mapId: get('GoogleMapsMapId'),
      quotesRoles: get('QuotesFeatureAllowedRoles'),
      yearInReviewLiveOn: get('YearInReviewLiveOn'),
      emailServer: get('EmailSmtpServer'),
      emailPort: get('EmailSmtpPort'),
      emailUser: get('EmailSmtpUsername'),
      // EmailSmtpPassword is write-only: we check if it exists but never load its value
      emailPassExists: this.settingsService.settingExists('EmailSmtpPassword'),
      emailFrom: get('EmailSenderEmail'),
      emailFromName: get('EmailSenderName'),
      turnstileEnabled: get('TurnstileEnabled'),
      turnstileSiteKey: get('TurnstileSiteKey'),
      // TurnstileSecretKey is write-only, like the SMTP password
      turnstileSecretExists: this.settingsService.settingExists('TurnstileSecretKey'),
      turnstileHostnames: get('TurnstileAllowedHostnames'),
      lowBalanceThreshold: get('LowBalanceThreshold'),
      saldoReminderThreshold: get('SaldoReminderThreshold'),
      largeTopUpAlertThreshold: get('LargeTopUpAlertThreshold'),
      minimumSaldo: get('MinimumSaldo'),
      orderSelfDeleteHours: get('OrderSelfDeleteHours'),
      topUpInstructions: get('TopUpInstructions'),
      topUpIban: get('TopUpIban'),
      topUpAccountName: get('TopUpAccountName'),
      topUpPaymentLink: get('TopUpPaymentLink'),
      topUpShowQr: get('TopUpShowQr'),
      retentionNotificationsDays: get('RetentionNotificationsDays'),
      retentionAuditDays: get('RetentionAuditDays'),
      retentionPushTokensDays: get('RetentionPushTokensDays'),
      retentionUnconfirmedAccountDays: get('RetentionUnconfirmedAccountDays'),
      retentionEventPhotosDays: get('RetentionEventPhotosDays'),
      eventPhotosMaxPerEvent: get('EventPhotosMaxPerEvent'),
      christmasTheme: get(CHRISTMAS_THEME_SETTING),
      kioskScreensaverLiveDisplay: get(SCREENSAVER_LIVE_DISPLAY_SETTING),
      kioskScreensaverBouncingLogo: get(SCREENSAVER_BOUNCING_LOGO_SETTING),
      disabledFeatures: get(DISABLED_FEATURES_SETTING)
    }).subscribe({
      next: (results) => {
        this.passwordIsSet.set(results.emailPassExists);
        this.turnstileSecretIsSet.set(results.turnstileSecretExists);
        this.globalSettingsForm.patchValue({ 
          whatsNewContent: results.whatsNew.value,
          googleMapsApiKey: results.mapsKey.value,
          googleMapsMapId: results.mapId.value,
          quotesAllowedRoles: results.quotesRoles.value ? results.quotesRoles.value.split(',').map(r => r.trim()) : [],
          yearInReviewLiveOn: results.yearInReviewLiveOn.value,
          emailSmtpServer: results.emailServer.value,
          emailSmtpPort: results.emailPort.value,
          emailSmtpUsername: results.emailUser.value,
          // password intentionally not patched — never retrieved from API
          emailSenderEmail: results.emailFrom.value,
          emailSenderName: results.emailFromName.value,
          turnstileEnabled: results.turnstileEnabled.value === 'true',
          turnstileSiteKey: results.turnstileSiteKey.value,
          turnstileAllowedHostnames: results.turnstileHostnames.value,
          lowBalanceThreshold: results.lowBalanceThreshold.value,
          saldoReminderThreshold: results.saldoReminderThreshold.value,
          largeTopUpAlertThreshold: results.largeTopUpAlertThreshold.value,
          minimumSaldo: results.minimumSaldo.value,
          orderSelfDeleteHours: results.orderSelfDeleteHours.value,
          topUpInstructions: AdminGlobalSettingsComponent.decodeText(results.topUpInstructions.value),
          topUpIban: results.topUpIban.value,
          topUpAccountName: AdminGlobalSettingsComponent.decodeText(results.topUpAccountName.value),
          topUpPaymentLink: AdminGlobalSettingsComponent.decodeText(results.topUpPaymentLink.value),
          topUpShowQr: results.topUpShowQr.value === 'true',
          retentionNotificationsDays: results.retentionNotificationsDays.value,
          retentionAuditDays: results.retentionAuditDays.value,
          retentionPushTokensDays: results.retentionPushTokensDays.value,
          retentionUnconfirmedAccountDays: results.retentionUnconfirmedAccountDays.value,
          retentionEventPhotosDays: results.retentionEventPhotosDays.value,
          eventPhotosMaxPerEvent: results.eventPhotosMaxPerEvent.value,
          christmasTheme: parseChristmasThemeMode(results.christmasTheme.value),
          kioskScreensaverLiveDisplay: settingIsOn(results.kioskScreensaverLiveDisplay.value),
          kioskScreensaverBouncingLogo: settingIsOn(results.kioskScreensaverBouncingLogo.value),
          enabledFeatures: AdminGlobalSettingsComponent.enabledFeatures(results.disabledFeatures.value)
        });
        this.globalSettingsForm.markAsPristine();
        this.loaded = this.globalSettingsForm.getRawValue();
      },
      error: () => {
        this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().load_failed });
      }
    });
  }

  /** Everyone who saw "Ontdek SSSKL" before now gets it once more (global setting FeatureTourResetOn). */
  confirmResetDiscover(): void {
    this.confirmationService.confirm({
      header: this.ls.t().discover_reset_title,
      message: this.ls.t().discover_reset_confirm,
      icon: 'pi pi-refresh',
      acceptLabel: this.ls.t().discover_reset_button,
      rejectLabel: this.ls.t().cancel,
      accept: () => this.resetDiscover(),
    });
  }

  private resetDiscover(): void {
    this.resettingDiscover.set(true);
    this.settingsService.updateSetting('FeatureTourResetOn', { value: new Date().toISOString() }).pipe(
      finalize(() => this.resettingDiscover.set(false))
    ).subscribe({
      next: () => this.messageService.add({ severity: 'success', summary: this.ls.t().success, detail: this.ls.t().discover_reset_done }),
      error: () => this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().gs_save_failed }),
    });
  }

  testEmail(): void {
    if (this.globalSettingsForm.dirty) {
      this.messageService.add({ severity: 'warn', summary: this.ls.t().gs_save_first, detail: this.ls.t().gs_save_first_detail });
      return;
    }

    this.sendingTestEmail.set(true);
    this.settingsService.sendTestEmail().pipe(
      finalize(() => this.sendingTestEmail.set(false))
    ).subscribe({
      next: (res) => {
        this.messageService.add({ severity: 'success', summary: this.ls.t().success, detail: res.message });
      },
      error: (err) => {
        this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: err.error?.message || this.ls.t().gs_email_test_failed });
      }
    });
  }

  save(): void {
    if (this.globalSettingsForm.invalid) return;

    this.saving.set(true);
    const formValue = this.globalSettingsForm.getRawValue();

    const controls = this.globalSettingsForm.controls;
    const updates = (Object.keys(AdminGlobalSettingsComponent.settingKeys) as (keyof typeof controls)[])
      .filter(name => controls[name].dirty)
      // Write-only secrets are only sent when a new value was typed; empty keeps the stored one
      .filter(name => !AdminGlobalSettingsComponent.writeOnly.has(name) || String(formValue[name]).trim() !== '')
      .map(name => this.settingsService.updateSetting(
        AdminGlobalSettingsComponent.settingKeys[name],
        { value: AdminGlobalSettingsComponent.serialize(formValue[name]) }));

    if (updates.length === 0) {
      this.saving.set(false);
      return;
    }

    forkJoin(updates)
      .pipe(finalize(() => this.saving.set(false)))
      .subscribe({
        next: () => {
          this.messageService.add({ severity: 'success', summary: this.ls.t().success, detail: this.ls.t().global_settings_updated });
          // Shows the new choice at once, not only after the next page load.
          this.festive.mode.set(formValue.christmasTheme);
          // The admin's own menu follows switched features at once.
          if (controls.enabledFeatures.dirty) this.auth.reloadCurrentUser().subscribe({ error: () => undefined });
          if (formValue.emailSmtpPassword.trim()) this.passwordIsSet.set(true);
          if (formValue.turnstileSecretKey.trim()) this.turnstileSecretIsSet.set(true);
          controls.emailSmtpPassword.reset('');
          controls.turnstileSecretKey.reset('');
          this.globalSettingsForm.markAsPristine();
          this.loaded = this.globalSettingsForm.getRawValue();
        },
        error: () => {
          this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().gs_save_failed });
        }
      });
  }
}
