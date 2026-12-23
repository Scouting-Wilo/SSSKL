import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { describe, it, expect, beforeEach, vi } from 'vitest';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import AdminGlobalSettingsComponent from './admin-global-settings.component';
import { GlobalSettingsService } from '../services/global-settings.service';
import { RoleService } from '../services/role.service';

describe('AdminGlobalSettingsComponent', () => {
  let settings: Record<string, string>;
  let auth: { reloadCurrentUser: ReturnType<typeof vi.fn> };
  let settingsService: {
    getSetting: ReturnType<typeof vi.fn>;
    settingExists: ReturnType<typeof vi.fn>;
    updateSetting: ReturnType<typeof vi.fn>;
    sendTestEmail: ReturnType<typeof vi.fn>;
  };

  let confirmation: { confirm: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    // Optimus UI's tab list measures itself; jsdom has no ResizeObserver.
    globalThis.ResizeObserver ??= class {
      observe() { /* not needed in jsdom */ }
      unobserve() { /* not needed in jsdom */ }
      disconnect() { /* not needed in jsdom */ }
    } as unknown as typeof ResizeObserver;
    auth = { reloadCurrentUser: vi.fn(() => of({})) };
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
        { provide: ConfirmationService, useValue: confirmation },
        { provide: AuthService, useValue: auth },
        provideRouter([])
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

  it('renders the Turnstile card with the secret marked as set on the security tab', () => {
    const fixture = TestBed.createComponent(AdminGlobalSettingsComponent);
    fixture.detectChanges();
    fixture.componentInstance.selectTab('security');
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

  it('saves the Jaaroverzicht go-live day, empty to hide it', () => {
    const component = create();
    const control = component.globalSettingsForm.controls.yearInReviewLiveOn;
    control.setValue('20 december');
    expect(control.valid).toBe(false);

    control.setValue('2026-12-20');
    control.markAsDirty();
    component.save();
    expect(settingsService.updateSetting).toHaveBeenCalledWith('YearInReviewLiveOn', { value: '2026-12-20' });

    control.setValue('');
    expect(control.valid).toBe(true);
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

  it('groups the settings into tabs and opens the one named in ?tab=', async () => {
    await TestBed.inject(Router).navigateByUrl('/?tab=privacy');
    const fixture = TestBed.createComponent(AdminGlobalSettingsComponent);
    fixture.detectChanges();

    const tabs = Array.from(fixture.nativeElement.querySelectorAll('p-tab') as NodeListOf<HTMLElement>).map(t => t.textContent?.trim());
    expect(tabs).toEqual(['Algemeen', 'Functies', 'Bestellingen en saldo', 'Koppelingen', 'Beveiliging', 'Privacy']);
    expect(fixture.componentInstance.activeTab()).toBe('privacy');
  });

  it('shows a switch per feature, on unless listed in DisabledFeatures', async () => {
    settings['DisabledFeatures'] = 'quotes, CHOOSER';
    await TestBed.inject(Router).navigateByUrl('/?tab=features');
    const fixture = TestBed.createComponent(AdminGlobalSettingsComponent);
    fixture.detectChanges();

    const features = fixture.componentInstance.globalSettingsForm.controls.enabledFeatures.getRawValue();
    expect(features.quotes).toBe(false);
    expect(features.chooser).toBe(false);
    expect(features.events).toBe(true);
    const labels = Array.from(fixture.nativeElement.querySelectorAll('.feature-list label') as NodeListOf<HTMLElement>)
      .map(l => l.textContent?.trim());
    expect(labels).toEqual(['Quotes', 'Evenementen', 'Datumpeilingen', 'Saldo overmaken', 'Achievements', 'Jaaroverzicht', 'Vingeren', 'Productwensen', 'Lootjes trekken']);
    expect(fixture.nativeElement.querySelectorAll('.feature-list p-toggleswitch').length).toBe(9);
  });

  it('saves the switched-off features and reloads the own account so the menu follows', () => {
    const component = create();
    const features = component.globalSettingsForm.controls.enabledFeatures;
    features.controls.events.setValue(false);
    features.controls.saldoTransfers.setValue(false);
    features.markAsDirty();

    component.save();

    expect(settingsService.updateSetting).toHaveBeenCalledWith('DisabledFeatures', { value: 'events,saldoTransfers' });
    expect(auth.reloadCurrentUser).toHaveBeenCalled();
    expect(component.sectionDirty('features')).toBe(false);
  });

  it('saves everything switched on again as an empty list', () => {
    settings['DisabledFeatures'] = 'achievements';
    const component = create();
    const features = component.globalSettingsForm.controls.enabledFeatures;
    features.controls.achievements.setValue(true);
    features.markAsDirty();
    expect(component.sectionDirty('features')).toBe(true);

    component.save();

    expect(settingsService.updateSetting).toHaveBeenCalledWith('DisabledFeatures', { value: '' });
  });

  it('ignores an unknown ?tab= and keeps the general tab', async () => {
    await TestBed.inject(Router).navigateByUrl('/?tab=nope');
    expect(create().activeTab()).toBe('general');
  });

  it('marks the tabs with unsaved or invalid fields and counts the changes', () => {
    const fixture = TestBed.createComponent(AdminGlobalSettingsComponent);
    fixture.detectChanges();
    const component = fixture.componentInstance;
    const c = component.globalSettingsForm.controls;

    c.minimumSaldo.setValue('-5');
    c.minimumSaldo.markAsDirty();
    c.retentionAuditDays.setValue('lang');
    c.retentionAuditDays.markAsDirty();
    fixture.detectChanges();

    expect(component.sectionDirty('orders')).toBe(true);
    expect(component.sectionDirty('security')).toBe(false);
    expect(component.sectionInvalid('privacy')).toBe(true);
    expect(component.sectionInvalid('orders')).toBe(false);
    expect(component.dirtyCount()).toBe(2);
    expect(fixture.nativeElement.querySelector('.section-dot')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('.save-bar').textContent).toContain('Controleer de rood gemarkeerde velden');
  });

  it('shows how many changes are unsaved', () => {
    const fixture = TestBed.createComponent(AdminGlobalSettingsComponent);
    fixture.detectChanges();
    const c = fixture.componentInstance.globalSettingsForm.controls;
    c.minimumSaldo.setValue('-5');
    c.minimumSaldo.markAsDirty();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.save-bar').textContent).toContain('1 niet-opgeslagen wijziging(en)');
  });

  it('hides the save bar while nothing changed', () => {
    const fixture = TestBed.createComponent(AdminGlobalSettingsComponent);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.save-bar')).toBeNull();
  });

  it('discards changes back to the loaded values', () => {
    const component = create();
    const c = component.globalSettingsForm.controls;
    c.turnstileSiteKey.setValue('other');
    c.turnstileSiteKey.markAsDirty();
    c.turnstileSecretKey.setValue('typed');
    c.turnstileSecretKey.markAsDirty();

    component.discard();

    expect(c.turnstileSiteKey.value).toBe('site-key');
    expect(c.turnstileSecretKey.value).toBe('');
    expect(component.globalSettingsForm.dirty).toBe(false);
    expect(component.dirtyCount()).toBe(0);
  });
});
