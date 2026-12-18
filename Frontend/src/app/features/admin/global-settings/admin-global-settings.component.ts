import { Component, ChangeDetectionStrategy, inject, signal, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { EditorModule } from '@openng/optimus-ui/editor';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { PasswordModule } from '@openng/optimus-ui/password';
import { DividerModule } from '@openng/optimus-ui/divider';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { GlobalSettingsService } from '../services/global-settings.service';
import { LanguageService } from '../../../core/services/language.service';
import { MultiSelectModule } from '@openng/optimus-ui/multiselect';
import { ToggleSwitchModule } from '@openng/optimus-ui/toggleswitch';
import { SelectButtonModule } from '@openng/optimus-ui/selectbutton';
import { RoleService } from '../../admin/services/role.service';
import { Role } from '../../../core/models/role.model';
import { finalize, forkJoin, of, catchError, map } from 'rxjs';
import { CHRISTMAS_THEME_SETTING, ChristmasThemeMode, FestiveService, parseChristmasThemeMode } from '../../../core/services/festive.service';

@Component({
  selector: 'app-admin-global-settings',
  standalone: true,
  imports: [
    CommonModule,
    ReactiveFormsModule,
    EditorModule,
    ButtonModule,
    CardModule,
    InputTextModule,
    PasswordModule,
    DividerModule,
    MultiSelectModule,
    ToggleSwitchModule,
    SelectButtonModule
  ],
  template: `
    <div class="flex flex-col gap-6 max-w-4xl mx-auto pb-12">
      <div class="flex justify-between items-center">
        <h1 class="text-2xl font-bold m-0 text-surface-900 dark:text-surface-0">{{ ls.t().global_settings_admin }}</h1>
      </div>

      <form [formGroup]="globalSettingsForm" (ngSubmit)="save()" class="flex flex-col gap-6">
        <!-- API Configuration -->
        <p-card header="API Configuratie" subheader="Configureer externe API details hier.">
          <div class="flex flex-col gap-4">
            <div class="flex flex-col gap-2">
              <label for="googleMapsApiKey" class="font-bold">Google Maps API Key</label>
              <p-password 
                id="googleMapsApiKey" 
                formControlName="googleMapsApiKey" 
                [toggleMask]="true" 
                [feedback]="false" 
                class="w-full" 
                inputStyleClass="w-full"
                [placeholder]="'AIza...'"
              ></p-password>
              <small class="text-surface-500">Deze sleutel wordt gebruikt voor de locatiezoeker en kaartweergave.</small>
            </div>

            <div class="flex flex-col gap-2">
              <label for="googleMapsMapId" class="font-bold">Google Maps Map ID</label>
              <input 
                pInputText
                id="googleMapsMapId" 
                formControlName="googleMapsMapId" 
                class="w-full" 
                [placeholder]="'8e0a97...'"
              />
              <small class="text-surface-500">Vereist voor moderne "Advanced Markers". Maak deze aan in de Google Maps Console.</small>
            </div>
          </div>
        </p-card>

        <!-- Email Configuration -->
        <p-card header="Email Configuratie (SMTP)" subheader="Configureer de SMTP server voor het versturen van emails.">
          <div class="flex flex-col gap-4">
            <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
              <div class="flex flex-col gap-2">
                <label for="emailSmtpServer" class="font-bold">SMTP Server</label>
                <input pInputText id="emailSmtpServer" formControlName="emailSmtpServer" placeholder="smtp.gmail.com" />
              </div>
              <div class="flex flex-col gap-2">
                <label for="emailSmtpPort" class="font-bold">SMTP Poort</label>
                <input pInputText id="emailSmtpPort" formControlName="emailSmtpPort" placeholder="587" />
              </div>
            </div>

            <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
              <div class="flex flex-col gap-2">
                <label for="emailSmtpUsername" class="font-bold">Gebruikersnaam / Email</label>
                <input pInputText id="emailSmtpUsername" formControlName="emailSmtpUsername" placeholder="info@domain.com" />
              </div>
              <div class="flex flex-col gap-2">
                <label for="emailSmtpPassword" class="font-bold">Wachtwoord / App Password</label>
                <p-password 
                  id="emailSmtpPassword" 
                  formControlName="emailSmtpPassword" 
                  [toggleMask]="true" 
                  [feedback]="false" 
                  class="w-full" 
                  inputStyleClass="w-full"
                  [placeholder]="passwordIsSet() ? '●●●●●●●● (reeds ingesteld)' : 'App wachtwoord invoeren'"
                ></p-password>
                @if (passwordIsSet() && !globalSettingsForm.controls.emailSmtpPassword.dirty) {
                  <small class="text-emerald-600 flex items-center gap-1"><i class="pi pi-lock"></i> Wachtwoord is ingesteld. Laat leeg om het huidige wachtwoord te behouden.</small>
                }
              </div>
            </div>

            <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
              <div class="flex flex-col gap-2">
                <label for="emailSenderEmail" class="font-bold">Afzender Email</label>
                <input pInputText id="emailSenderEmail" formControlName="emailSenderEmail" placeholder="no-reply@domain.com" />
              </div>
              <div class="flex flex-col gap-2">
                <label for="emailSenderName" class="font-bold">Afzender Naam</label>
                <input pInputText id="emailSenderName" formControlName="emailSenderName" placeholder="Scouting Wilo" />
              </div>
            </div>

            <p-divider></p-divider>
            
            <div class="flex items-center justify-between">
              <span class="text-surface-600 text-sm">Sla de instellingen eerst op voordat je een test-email verstuurt.</span>
              <p-button 
                label="Verstuur Test Email" 
                icon="pi pi-envelope" 
                severity="secondary" 
                (onClick)="testEmail()" 
                [loading]="sendingTestEmail()" />
            </div>
          </div>
        </p-card>
        
        <!-- Cloudflare Turnstile -->
        <p-card header="Beveiliging (Cloudflare Turnstile)" subheader="Botbescherming op inloggen, registreren, wachtwoord vergeten en bevestigingsmail opnieuw versturen.">
          <div class="flex flex-col gap-4">
            <div class="flex items-center gap-3">
              <p-toggleswitch inputId="turnstileEnabled" formControlName="turnstileEnabled" />
              <label for="turnstileEnabled" class="font-bold">Turnstile inschakelen</label>
            </div>
            <small class="text-surface-500">Werkt pas als zowel de sitekey als de geheime sleutel zijn ingevuld. Wijzigingen zijn binnen 30 seconden actief.</small>

            <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
              <div class="flex flex-col gap-2">
                <label for="turnstileSiteKey" class="font-bold">Sitekey</label>
                <input pInputText id="turnstileSiteKey" formControlName="turnstileSiteKey" placeholder="0x4AAAAAAA..." />
              </div>
              <div class="flex flex-col gap-2">
                <label for="turnstileSecretKey" class="font-bold">Geheime sleutel</label>
                <p-password
                  inputId="turnstileSecretKey"
                  formControlName="turnstileSecretKey"
                  [toggleMask]="true"
                  [feedback]="false"
                  class="w-full"
                  inputStyleClass="w-full"
                  [placeholder]="turnstileSecretIsSet() ? '●●●●●●●● (reeds ingesteld)' : '0x4AAAAAAA...'"
                ></p-password>
                @if (turnstileSecretIsSet() && !globalSettingsForm.controls.turnstileSecretKey.dirty) {
                  <small class="text-emerald-600 flex items-center gap-1"><i class="pi pi-lock"></i> Sleutel is ingesteld. Laat leeg om de huidige te behouden.</small>
                }
              </div>
            </div>

            <div class="flex flex-col gap-2">
              <label for="turnstileAllowedHostnames" class="font-bold">Toegestane hostnamen</label>
              <input pInputText id="turnstileAllowedHostnames" formControlName="turnstileAllowedHostnames" placeholder="ssskl.scoutingwilo.nl" />
              <small class="text-surface-500">Kommagescheiden. Leeg laten om de standaard domeinen van de app te gebruiken. Gebruik nooit localhost in productie.</small>
            </div>
          </div>
        </p-card>

        <!-- Push warnings -->
        <p-card header="Pushmeldingen" subheader="Waarschuwingen die leden en beheerders automatisch krijgen.">
          <div class="flex flex-col gap-2">
            <label for="lowBalanceThreshold" class="font-bold">{{ ls.t().low_balance_threshold }}</label>
            <input pInputText id="lowBalanceThreshold" formControlName="lowBalanceThreshold" inputmode="decimal" placeholder="5,00"
                   aria-describedby="lowBalanceThresholdHelp" class="w-full md:w-48" />
            <small id="lowBalanceThresholdHelp" class="text-surface-500">{{ ls.t().low_balance_threshold_help }}</small>
          </div>
          <div class="flex flex-col gap-2 mt-4">
            <label for="saldoReminderThreshold" class="font-bold">{{ ls.t().saldo_reminder_threshold }}</label>
            <input pInputText id="saldoReminderThreshold" formControlName="saldoReminderThreshold" inputmode="decimal" placeholder="0,00"
                   aria-describedby="saldoReminderThresholdHelp" class="w-full md:w-48" />
            <small id="saldoReminderThresholdHelp" class="text-surface-500">{{ ls.t().saldo_reminder_threshold_help }}</small>
          </div>
          <div class="flex flex-col gap-2 mt-4">
            <label for="largeTopUpAlertThreshold" class="font-bold">{{ ls.t().large_top_up_alert_threshold }}</label>
            <input pInputText id="largeTopUpAlertThreshold" formControlName="largeTopUpAlertThreshold" inputmode="decimal" placeholder="100"
                   aria-describedby="largeTopUpAlertThresholdHelp" class="w-full md:w-48"
                   [attr.aria-invalid]="globalSettingsForm.controls.largeTopUpAlertThreshold.invalid" />
            <small id="largeTopUpAlertThresholdHelp" class="text-surface-500">{{ ls.t().large_top_up_alert_threshold_help }}</small>
          </div>
        </p-card>

        <!-- Order rules -->
        <p-card header="Bestellingen" subheader="Regels voor bestellen en verwijderen.">
          <div class="flex flex-col gap-2">
            <label for="minimumSaldo" class="font-bold">{{ ls.t().minimum_saldo }}</label>
            <input pInputText id="minimumSaldo" formControlName="minimumSaldo" inputmode="decimal" placeholder="-10,00"
                   aria-describedby="minimumSaldoHelp" class="w-full md:w-48"
                   [attr.aria-invalid]="globalSettingsForm.controls.minimumSaldo.invalid" />
            <small id="minimumSaldoHelp" class="text-surface-500">{{ ls.t().minimum_saldo_help }}</small>
          </div>
          <div class="flex flex-col gap-2 mt-4">
            <label for="orderSelfDeleteHours" class="font-bold">{{ ls.t().order_self_delete_hours }}</label>
            <input pInputText id="orderSelfDeleteHours" formControlName="orderSelfDeleteHours" inputmode="numeric" placeholder="24"
                   aria-describedby="orderSelfDeleteHoursHelp" class="w-full md:w-48"
                   [attr.aria-invalid]="globalSettingsForm.controls.orderSelfDeleteHours.invalid" />
            <small id="orderSelfDeleteHoursHelp" class="text-surface-500">{{ ls.t().order_self_delete_hours_help }}</small>
          </div>
        </p-card>

        <!-- Data retention -->
        <p-card [header]="ls.t().retention_settings_title" [subheader]="ls.t().retention_settings_desc">
          <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
            <div class="flex flex-col gap-2">
              <label for="retentionNotificationsDays" class="font-bold">{{ ls.t().retention_notifications_days }}</label>
              <input pInputText id="retentionNotificationsDays" formControlName="retentionNotificationsDays" inputmode="numeric" placeholder="180"
                     aria-describedby="retentionNotificationsDaysHelp" class="w-full md:w-48"
                     [attr.aria-invalid]="globalSettingsForm.controls.retentionNotificationsDays.invalid" />
              <small id="retentionNotificationsDaysHelp" class="text-surface-500">{{ ls.t().retention_notifications_days_help }}</small>
            </div>
            <div class="flex flex-col gap-2">
              <label for="retentionAuditDays" class="font-bold">{{ ls.t().retention_audit_days }}</label>
              <input pInputText id="retentionAuditDays" formControlName="retentionAuditDays" inputmode="numeric" placeholder="730"
                     aria-describedby="retentionAuditDaysHelp" class="w-full md:w-48"
                     [attr.aria-invalid]="globalSettingsForm.controls.retentionAuditDays.invalid" />
              <small id="retentionAuditDaysHelp" class="text-surface-500">{{ ls.t().retention_audit_days_help }}</small>
            </div>
            <div class="flex flex-col gap-2">
              <label for="retentionPushTokensDays" class="font-bold">{{ ls.t().retention_push_tokens_days }}</label>
              <input pInputText id="retentionPushTokensDays" formControlName="retentionPushTokensDays" inputmode="numeric" placeholder="180"
                     aria-describedby="retentionPushTokensDaysHelp" class="w-full md:w-48"
                     [attr.aria-invalid]="globalSettingsForm.controls.retentionPushTokensDays.invalid" />
              <small id="retentionPushTokensDaysHelp" class="text-surface-500">{{ ls.t().retention_push_tokens_days_help }}</small>
            </div>
            <div class="flex flex-col gap-2">
              <label for="retentionUnconfirmedAccountDays" class="font-bold">{{ ls.t().retention_unconfirmed_days }}</label>
              <input pInputText id="retentionUnconfirmedAccountDays" formControlName="retentionUnconfirmedAccountDays" inputmode="numeric" placeholder="7"
                     aria-describedby="retentionUnconfirmedAccountDaysHelp" class="w-full md:w-48"
                     [attr.aria-invalid]="globalSettingsForm.controls.retentionUnconfirmedAccountDays.invalid" />
              <small id="retentionUnconfirmedAccountDaysHelp" class="text-surface-500">{{ ls.t().retention_unconfirmed_days_help }}</small>
            </div>
          </div>
        </p-card>

        <!-- "Ontdek SSSKL": show the page once more to everyone -->
        <p-card [header]="ls.t().discover_reset_title" [subheader]="ls.t().discover_reset_desc">
          <p-button type="button" icon="pi pi-refresh" severity="secondary" [label]="ls.t().discover_reset_button"
                    [loading]="resettingDiscover()" (onClick)="confirmResetDiscover()" />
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

                <!-- Quotes Feature Configuration -->
        <p-card header="Quotes Feature" subheader="Configureer wie de Quotes feature mag gebruiken.">
          <div class="flex flex-col gap-2">
            <label for="quotesRoles" class="font-bold">Toegestane Rollen</label>
            <p-multiselect 
              id="quotesRoles" 
              formControlName="quotesAllowedRoles" 
              [options]="availableRoles()" 
              optionLabel="name" 
              optionValue="name" 
              [placeholder]="'Selecteer rollen'" 
              display="chip"
              class="w-full">
            </p-multiselect>
            <small class="text-surface-500">Laat leeg om iedereen toegang te geven. De controller heeft zijn eigen check.</small>
          </div>
        </p-card>

        <!-- What's New Content -->
        <p-card [header]="ls.t().whats_new_settings_section_title" [subheader]="ls.t().whats_new_settings_section_desc">
          <div class="flex flex-col gap-2">
            <p-editor formControlName="whatsNewContent" [style]="{ height: '400px' }">
              <ng-template #header>
                <span class="ql-formats">
                  <button type="button" class="ql-bold" aria-label="Bold"></button>
                  <button type="button" class="ql-italic" aria-label="Italic"></button>
                  <button type="button" class="ql-underline" aria-label="Underline"></button>
                </span>
                <span class="ql-formats">
                  <button type="button" class="ql-list" value="ordered" aria-label="Ordered List"></button>
                  <button type="button" class="ql-list" value="bullet" aria-label="Bullet List"></button>
                </span>
                <span class="ql-formats">
                  <button type="button" class="ql-link" aria-label="Insert Link"></button>
                </span>
              </ng-template>
            </p-editor>
          </div>
        </p-card>

        <div class="flex justify-end sticky bottom-4 z-10">
          <p-button 
            [label]="ls.t().save" 
            icon="pi pi-check" 
            type="submit" 
            [loading]="saving()" 
            [disabled]="globalSettingsForm.invalid || !globalSettingsForm.dirty" />
        </div>
      </form>
    </div>
  `,
  styles: [],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export default class AdminGlobalSettingsComponent implements OnInit {
  /** Form control → GlobalSettings key. */
  private static readonly settingKeys = {
    whatsNewContent: 'WhatsNewContent',
    googleMapsApiKey: 'GoogleMapsApiKey',
    googleMapsMapId: 'GoogleMapsMapId',
    quotesAllowedRoles: 'QuotesFeatureAllowedRoles',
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
    retentionNotificationsDays: 'RetentionNotificationsDays',
    retentionAuditDays: 'RetentionAuditDays',
    retentionPushTokensDays: 'RetentionPushTokensDays',
    retentionUnconfirmedAccountDays: 'RetentionUnconfirmedAccountDays',
    christmasTheme: CHRISTMAS_THEME_SETTING
  } as const;

  /** Euro amounts such as "5", "-20" or "2,50". */
  private static readonly moneyPattern = /^\s*-?\d+([.,]\d{1,2})?\s*$/;

  /** Whole hours such as "0" or "24". */
  private static readonly hoursPattern = /^\s*\d{1,4}\s*$/;

  /** Whole days such as "0" (keep forever) or "730". */
  private static readonly daysPattern = /^\s*\d{1,5}\s*$/;

  private static readonly writeOnly = new Set<string>(['emailSmtpPassword', 'turnstileSecretKey']);

  private static serialize(value: string | boolean | string[]): string {
    if (Array.isArray(value)) return value.join(',');
    return String(value);
  }

  private readonly settingsService = inject(GlobalSettingsService);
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
    retentionNotificationsDays: ['', Validators.pattern(AdminGlobalSettingsComponent.daysPattern)],
    retentionAuditDays: ['', Validators.pattern(AdminGlobalSettingsComponent.daysPattern)],
    retentionPushTokensDays: ['', Validators.pattern(AdminGlobalSettingsComponent.daysPattern)],
    retentionUnconfirmedAccountDays: ['', Validators.pattern(AdminGlobalSettingsComponent.daysPattern)],
    christmasTheme: ['auto' as ChristmasThemeMode]
  });

  readonly christmasThemeOptions: { label: string; value: ChristmasThemeMode }[] = [
    { label: this.ls.t().christmas_theme_auto, value: 'auto' },
    { label: this.ls.t().christmas_theme_on, value: 'on' },
    { label: this.ls.t().christmas_theme_off, value: 'off' }
  ];

  availableRoles = signal<Role[]>([]);
  private readonly roleService = inject(RoleService);

  ngOnInit(): void {
    this.loadContent();
    this.loadRoles();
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
      retentionNotificationsDays: get('RetentionNotificationsDays'),
      retentionAuditDays: get('RetentionAuditDays'),
      retentionPushTokensDays: get('RetentionPushTokensDays'),
      retentionUnconfirmedAccountDays: get('RetentionUnconfirmedAccountDays'),
      christmasTheme: get(CHRISTMAS_THEME_SETTING)
    }).subscribe({
      next: (results) => {
        this.passwordIsSet.set(results.emailPassExists);
        this.turnstileSecretIsSet.set(results.turnstileSecretExists);
        this.globalSettingsForm.patchValue({ 
          whatsNewContent: results.whatsNew.value,
          googleMapsApiKey: results.mapsKey.value,
          googleMapsMapId: results.mapId.value,
          quotesAllowedRoles: results.quotesRoles.value ? results.quotesRoles.value.split(',').map(r => r.trim()) : [],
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
          retentionNotificationsDays: results.retentionNotificationsDays.value,
          retentionAuditDays: results.retentionAuditDays.value,
          retentionPushTokensDays: results.retentionPushTokensDays.value,
          retentionUnconfirmedAccountDays: results.retentionUnconfirmedAccountDays.value,
          christmasTheme: parseChristmasThemeMode(results.christmasTheme.value)
        });
        this.globalSettingsForm.markAsPristine();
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
      error: () => this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: 'Opslaan mislukt' }),
    });
  }

  testEmail(): void {
    if (this.globalSettingsForm.dirty) {
      this.messageService.add({ severity: 'warn', summary: 'Sla eerst op', detail: 'Sla je wijzigingen op voordat je test.' });
      return;
    }

    this.sendingTestEmail.set(true);
    this.settingsService.sendTestEmail().pipe(
      finalize(() => this.sendingTestEmail.set(false))
    ).subscribe({
      next: (res) => {
        this.messageService.add({ severity: 'success', summary: 'Success', detail: res.message });
      },
      error: (err) => {
        this.messageService.add({ severity: 'error', summary: 'Fout', detail: err.error?.message || 'Kon test email niet versturen' });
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
          if (formValue.emailSmtpPassword.trim()) this.passwordIsSet.set(true);
          if (formValue.turnstileSecretKey.trim()) this.turnstileSecretIsSet.set(true);
          controls.emailSmtpPassword.reset('');
          controls.turnstileSecretKey.reset('');
          this.globalSettingsForm.markAsPristine();
        },
        error: () => {
          this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: 'Opslaan mislukt' });
        }
      });
  }
}
