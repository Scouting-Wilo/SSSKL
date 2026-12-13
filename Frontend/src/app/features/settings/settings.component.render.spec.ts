import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { signal } from '@angular/core';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { MessageService } from 'primeng/api';
import { BehaviorSubject, of, throwError } from 'rxjs';
import SettingsComponent, { isReauthenticationError } from './settings.component';
import { AuthService } from '../../core/auth/auth.service';
import { WebAuthnService } from '../auth/services/webauthn.service';
import { ThemeService } from '../../core/services/theme.service';
import { PushNotificationService } from '../../core/services/push-notification.service';
import { EmbeddedService } from '../../core/services/embedded.service';
import { NotificationPreferencesService } from '../../core/services/notification-preferences.service';
import { GlobalSettingsService } from '../admin/services/global-settings.service';

describe('SettingsComponent (render)', () => {
  // PrimeNG's tab list measures itself; jsdom has no ResizeObserver.
  beforeAll(() => {
    globalThis.ResizeObserver ??= class {
      constructor(readonly callback: ResizeObserverCallback) {}
      observe() {}
      unobserve() {}
      disconnect() {}
    } as unknown as typeof ResizeObserver;
  });

  const queryParams = (tab?: string) => convertToParamMap(tab ? { tab } : {});
  let query: BehaviorSubject<ReturnType<typeof convertToParamMap>>;

  function setup(options: { embedded: boolean; tab?: string; manage2fa?: (request: unknown) => unknown; updateIdentityInfo?: (request: unknown) => unknown }) {
    query = new BehaviorSubject(queryParams(options.tab));
    TestBed.configureTestingModule({
      imports: [SettingsComponent, NoopAnimationsModule],
      providers: [
        provideRouter([]),
        MessageService,
        {
          provide: ActivatedRoute,
          useValue: { queryParamMap: query.asObservable() },
        },
        {
          provide: AuthService,
          useValue: {
            currentUser: signal({ id: 'u1', name: 'Jan', surname: 'Jansen', roles: ['User'] }),
            getIdentityInfo: () => of({ email: 'jan@example.com', isEmailConfirmed: true }),
            manage2fa: options.manage2fa ?? (() => of({ isTwoFactorEnabled: false, sharedKey: 'KEY', recoveryCodesLeft: 0 })),
            updateIdentityInfo: options.updateIdentityInfo ?? (() => of({ email: 'jan@example.com', isEmailConfirmed: true })),
            getPasskeys: () => of([]),
          },
        },
        { provide: WebAuthnService, useValue: {} },
        { provide: ThemeService, useValue: { mode: signal('auto'), setMode: () => undefined } },
        {
          provide: PushNotificationService,
          useValue: { isSupported: signal(false), isEnabled: signal(false) },
        },
        { provide: EmbeddedService, useValue: { isEmbedded: options.embedded } },
        { provide: NotificationPreferencesService, useValue: { get: () => of([]), update: () => of([]) } },
        { provide: GlobalSettingsService, useValue: { getSetting: () => of(null) } },
      ],
    });
    const fixture = TestBed.createComponent(SettingsComponent);
    fixture.detectChanges();
    return fixture;
  }

  function render(options: { embedded: boolean; tab?: string }) {
    return setup(options).nativeElement as HTMLElement;
  }

  it('shows all tabs and the colour mode in a browser', () => {
    const root = render({ embedded: false });

    expect(root.querySelector('h1')?.textContent).toContain('Gebruikersinstellingen');
    expect(root.querySelectorAll('p-tab')).toHaveLength(4);
    expect(root.querySelector('p-selectbutton')).not.toBeNull();
  });

  it('opens only the requested tab in the mobile app', () => {
    const root = render({ embedded: true, tab: 'security' });

    expect(root.querySelector('h1')?.textContent).toContain('Accountbeveiliging');
    expect(root.querySelector('p-tablist')).toBeNull();
    expect(root.querySelector('#newEmail')).not.toBeNull();
  });

  it('falls back to the profile tab, without colour mode or push, in the mobile app', () => {
    const root = render({ embedded: true, tab: 'unknown' });

    expect(root.querySelector('h1')?.textContent).toContain('Profiel');
    expect(root.querySelector('p-selectbutton')).toBeNull();
    expect(root.querySelector('p-toggleswitch')).toBeNull();
  });

  it('switches tab when the mobile app reuses the page for another tab', () => {
    const fixture = setup({ embedded: true, tab: 'security' });

    query.next(queryParams('personaldata'));
    fixture.detectChanges();

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('h1')?.textContent).toContain('Persoonlijke Gegevens');
    expect(root.querySelector('p-tabpanel[data-p-active="true"]')?.getAttribute('value')).toBe('personaldata');
  });

  describe('account changes that need the password or a 2FA code', () => {
    const enabled = { isTwoFactorEnabled: true, sharedKey: 'KEY', recoveryCodesLeft: 8 };

    it('sends six digits as an authenticator code and anything else as the password when turning 2FA off', () => {
      const manage2fa = vi.fn((_request: unknown) => of(enabled));
      const component = setup({ embedded: false, tab: 'security', manage2fa }).componentInstance;

      component.tfaConfirmControl.setValue('123456');
      component.onDisable2FA();
      expect(manage2fa).toHaveBeenLastCalledWith({ enable: false, twoFactorCode: '123456' });

      component.tfaConfirmControl.setValue('Geheim-Wachtw00rd');
      component.onResetRecoveryCodes();
      expect(manage2fa).toHaveBeenLastCalledWith({ resetRecoveryCodes: true, password: 'Geheim-Wachtw00rd' });
    });

    it('lets a new email address go with only the current password', () => {
      const component = setup({ embedded: false, tab: 'security' }).componentInstance;

      component.securityForm.setValue({ newEmail: 'nieuw@example.com', oldPassword: 'Geheim-Wachtw00rd', newPassword: '' });
      expect(component.isSecurityFormValid()).toBe(true);

      component.securityForm.setValue({ newEmail: '', oldPassword: 'Geheim-Wachtw00rd', newPassword: '' });
      expect(component.isSecurityFormValid()).toBe(false);

      component.securityForm.setValue({ newEmail: '', oldPassword: '', newPassword: 'Nieuw-Wachtw00rd' });
      expect(component.isSecurityFormValid()).toBe(false);
    });

    it('says the password or code was wrong when the API refuses for that reason', () => {
      const refusal = { error: { errors: { ReauthenticationRequired: ['x'] } } };
      let failNext = false;
      const fixture = setup({
        embedded: false,
        tab: 'security',
        manage2fa: () => (failNext ? throwError(() => refusal) : of(enabled)),
        updateIdentityInfo: () => throwError(() => refusal),
      });
      const component = fixture.componentInstance;
      const messages = vi.spyOn(TestBed.inject(MessageService), 'add');
      vi.spyOn(console, 'error').mockImplementation(() => undefined);
      failNext = true;

      component.securityForm.setValue({ newEmail: 'nieuw@example.com', oldPassword: 'fout', newPassword: '' });
      component.onSecuritySubmit();
      component.tfaConfirmControl.setValue('654321');
      component.onDisable2FA();
      component.onResetRecoveryCodes();

      const details = messages.mock.calls.map(([message]) => message.detail);
      expect(details).toEqual(Array(3).fill('Je huidige wachtwoord of code klopt niet.'));
    });

    it('shows the confirmation field once 2FA is on', () => {
      const fixture = setup({ embedded: false, tab: 'security', manage2fa: () => of(enabled) });
      fixture.detectChanges();
      const root = fixture.nativeElement as HTMLElement;
      expect(root.querySelector('#tfaConfirm')).not.toBeNull();
      expect(root.textContent).toContain('Code uit je authenticator-app of je wachtwoord');
    });

    it('recognises the API refusing a change without the password or code', () => {
      expect(isReauthenticationError({ error: { errors: { ReauthenticationRequired: ['x'] } } })).toBe(true);
      expect(isReauthenticationError({ error: { errors: { InvalidEmail: ['x'] } } })).toBe(false);
      expect(isReauthenticationError(null)).toBe(false);
    });
  });
});
