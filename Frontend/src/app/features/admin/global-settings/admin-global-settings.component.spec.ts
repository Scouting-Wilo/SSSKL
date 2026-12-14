import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { describe, it, expect, beforeEach, vi } from 'vitest';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import AdminGlobalSettingsComponent from './admin-global-settings.component';
import { GlobalSettingsService } from '../services/global-settings.service';
import { RoleService } from '../services/role.service';

describe('AdminGlobalSettingsComponent', () => {
  let settings: Record<string, string>;
  let settingsService: {
    getSetting: ReturnType<typeof vi.fn>;
    settingExists: ReturnType<typeof vi.fn>;
    updateSetting: ReturnType<typeof vi.fn>;
    sendTestEmail: ReturnType<typeof vi.fn>;
  };

  let confirmation: { confirm: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    confirmation = { confirm: vi.fn((options: { accept: () => void }) => options.accept()) };
    settings = {
      WhatsNewContent: '<p>Nieuw</p>',
      TurnstileEnabled: 'true',
      TurnstileSiteKey: 'site-key',
      TurnstileAllowedHostnames: 'ssskl.scoutingwilo.nl'
    };
    settingsService = {
      getSetting: vi.fn((key: string) => of({ key, value: settings[key] ?? '' })),
      settingExists: vi.fn((key: string) => of(key === 'TurnstileSecretKey')),
      updateSetting: vi.fn(() => of(undefined)),
      sendTestEmail: vi.fn()
    };

    TestBed.configureTestingModule({
      imports: [AdminGlobalSettingsComponent],
      providers: [
        { provide: GlobalSettingsService, useValue: settingsService },
        { provide: RoleService, useValue: { getAllRoles: vi.fn(() => of([])) } },
        { provide: MessageService, useValue: { add: vi.fn() } },
        { provide: ConfirmationService, useValue: confirmation }
      ]
    });
  });

  function create() {
    const fixture = TestBed.createComponent(AdminGlobalSettingsComponent);
    fixture.detectChanges();
    return fixture.componentInstance;
  }

  it('loads the Turnstile settings without ever reading the secret', () => {
    const component = create();
    const form = component.globalSettingsForm.getRawValue();

    expect(form.turnstileEnabled).toBe(true);
    expect(form.turnstileSiteKey).toBe('site-key');
    expect(form.turnstileAllowedHostnames).toBe('ssskl.scoutingwilo.nl');
    expect(form.turnstileSecretKey).toBe('');
    expect(component.turnstileSecretIsSet()).toBe(true);
    expect(settingsService.getSetting).not.toHaveBeenCalledWith('TurnstileSecretKey');
  });

  it('falls back to empty values for settings that are unset or fail to load', () => {
    settingsService.getSetting.mockImplementation((key: string) => {
      if (key === 'WhatsNewContent') return of(null);
      if (key === 'GoogleMapsApiKey') return throwError(() => new Error('boom'));
      return of({ key, value: settings[key] ?? '' });
    });

    const form = create().globalSettingsForm.getRawValue();

    expect(form.whatsNewContent).toBe('');
    expect(form.googleMapsApiKey).toBe('');
    expect(form.turnstileSiteKey).toBe('site-key');
  });

  it('renders the Turnstile card with the secret marked as set', () => {
    const fixture = TestBed.createComponent(AdminGlobalSettingsComponent);
    fixture.detectChanges();
    const text = fixture.nativeElement.textContent as string;

    expect(text).toContain('Cloudflare Turnstile');
    expect(text).toContain('Sleutel is ingesteld');
  });

  it('saves only changed settings, serialising toggles and role lists', () => {
    const component = create();
    const c = component.globalSettingsForm.controls;
    c.turnstileEnabled.setValue(false);
    c.turnstileEnabled.markAsDirty();
    c.quotesAllowedRoles.setValue(['Admin', 'User']);
    c.quotesAllowedRoles.markAsDirty();

    component.save();

    expect(settingsService.updateSetting).toHaveBeenCalledTimes(2);
    expect(settingsService.updateSetting).toHaveBeenCalledWith('TurnstileEnabled', { value: 'false' });
    expect(settingsService.updateSetting).toHaveBeenCalledWith('QuotesFeatureAllowedRoles', { value: 'Admin,User' });
    expect(component.globalSettingsForm.dirty).toBe(false);
  });

  it('saves a negative weekly saldo reminder threshold and rejects text', () => {
    const component = create();
    const control = component.globalSettingsForm.controls.saldoReminderThreshold;
    control.setValue('veel');
    expect(control.valid).toBe(false);

    control.setValue('-20');
    control.markAsDirty();
    component.save();

    expect(settingsService.updateSetting).toHaveBeenCalledWith('SaldoReminderThreshold', { value: '-20' });
  });

  it('saves the large top-up alert threshold, empty to turn it off', () => {
    const component = create();
    const control = component.globalSettingsForm.controls.largeTopUpAlertThreshold;
    control.setValue('veel');
    expect(control.valid).toBe(false);

    control.setValue('');
    control.markAsDirty();
    component.save();

    expect(settingsService.updateSetting).toHaveBeenCalledWith('LargeTopUpAlertThreshold', { value: '' });
  });

  it('saves the order rules: a negative minimum saldo and whole hours', () => {
    const component = create();
    const { minimumSaldo, orderSelfDeleteHours } = component.globalSettingsForm.controls;
    minimumSaldo.setValue('tien');
    orderSelfDeleteHours.setValue('1,5');
    expect(minimumSaldo.valid).toBe(false);
    expect(orderSelfDeleteHours.valid).toBe(false);

    minimumSaldo.setValue('-10,50');
    orderSelfDeleteHours.setValue('48');
    minimumSaldo.markAsDirty();
    orderSelfDeleteHours.markAsDirty();
    component.save();

    expect(settingsService.updateSetting).toHaveBeenCalledWith('MinimumSaldo', { value: '-10,50' });
    expect(settingsService.updateSetting).toHaveBeenCalledWith('OrderSelfDeleteHours', { value: '48' });
  });

  it('saves retention periods in whole days and rejects other values', () => {
    const component = create();
    const { retentionNotificationsDays, retentionAuditDays } = component.globalSettingsForm.controls;
    retentionNotificationsDays.setValue('-1');
    retentionAuditDays.setValue('half jaar');
    expect(retentionNotificationsDays.valid).toBe(false);
    expect(retentionAuditDays.valid).toBe(false);

    retentionNotificationsDays.setValue('90');
    retentionAuditDays.setValue('0');
    retentionNotificationsDays.markAsDirty();
    retentionAuditDays.markAsDirty();
    component.save();

    expect(settingsService.updateSetting).toHaveBeenCalledWith('RetentionNotificationsDays', { value: '90' });
    expect(settingsService.updateSetting).toHaveBeenCalledWith('RetentionAuditDays', { value: '0' });
  });

  it('keeps stored secrets when their field is left empty', () => {
    const component = create();
    const c = component.globalSettingsForm.controls;
    c.turnstileSecretKey.setValue('   ');
    c.turnstileSecretKey.markAsDirty();
    c.emailSmtpPassword.markAsDirty();

    component.save();

    expect(settingsService.updateSetting).not.toHaveBeenCalled();
    expect(component.saving()).toBe(false);
  });

  it('saves a new secret, then clears the field and marks it as set', () => {
    const component = create();
    component.turnstileSecretIsSet.set(false);
    const c = component.globalSettingsForm.controls;
    c.turnstileSecretKey.setValue('0xsecret');
    c.turnstileSecretKey.markAsDirty();

    component.save();

    expect(settingsService.updateSetting).toHaveBeenCalledWith('TurnstileSecretKey', { value: '0xsecret' });
    expect(component.turnstileSecretIsSet()).toBe(true);
    expect(c.turnstileSecretKey.value).toBe('');
  });

  it('resets Ontdek SSSKL for everyone after confirming, with the current time', () => {
    const component = create();

    component.confirmResetDiscover();

    expect(confirmation.confirm).toHaveBeenCalled();
    const call = settingsService.updateSetting.mock.calls.find(c => c[0] === 'FeatureTourResetOn');
    expect(call).toBeTruthy();
    expect(Date.parse((call![1] as { value: string }).value)).toBeGreaterThan(Date.now() - 60_000);
    expect(component.resettingDiscover()).toBe(false);
  });
});
