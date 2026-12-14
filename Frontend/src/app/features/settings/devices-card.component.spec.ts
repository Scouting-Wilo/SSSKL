import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { vi } from 'vitest';
import { DevicesCardComponent } from './devices-card.component';
import { DevicesService, UserDevice } from '../../core/services/devices.service';
import { AuthService } from '../../core/auth/auth.service';

describe('DevicesCardComponent', () => {
  const devices: UserDevice[] = [
    { id: 'd1', kind: 'App', platform: 'iOS', createdOn: '2026-12-01T10:00:00Z', lastSeenOn: '2026-12-08T10:00:00Z' },
    { id: 'd2', kind: 'Browser', platform: 'Firefox', createdOn: '2026-12-02T10:00:00Z', lastSeenOn: '2026-12-02T10:00:00Z' },
  ];
  let service: { getDevices: ReturnType<typeof vi.fn>; removeDevice: ReturnType<typeof vi.fn>; signOutEverywhere: ReturnType<typeof vi.fn> };
  let auth: { logout: ReturnType<typeof vi.fn> };
  let messages: { add: ReturnType<typeof vi.fn> };
  let confirmation: { confirm: ReturnType<typeof vi.fn> };

  async function render() {
    await TestBed.configureTestingModule({
      imports: [DevicesCardComponent, NoopAnimationsModule],
      providers: [
        { provide: DevicesService, useValue: service },
        { provide: AuthService, useValue: auth },
        { provide: MessageService, useValue: messages },
        { provide: ConfirmationService, useValue: confirmation },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(DevicesCardComponent);
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(() => {
    service = {
      getDevices: vi.fn(() => of(devices)),
      removeDevice: vi.fn(() => of(void 0)),
      signOutEverywhere: vi.fn(() => of(void 0)),
    };
    auth = { logout: vi.fn() };
    messages = { add: vi.fn() };
    confirmation = { confirm: vi.fn((options: { accept: () => void }) => options.accept()) };
  });

  it('lists the app and browsers', async () => {
    const text = (await render()).nativeElement.textContent as string;

    expect(text).toContain('SSSKL-app (iOS)');
    expect(text).toContain('Firefox (browser)');
  });

  it('removes a device', async () => {
    const fixture = await render();

    fixture.componentInstance.remove(devices[0]);
    fixture.detectChanges();

    expect(service.removeDevice).toHaveBeenCalledWith('d1');
    expect(fixture.componentInstance.devices().map(d => d.id)).toEqual(['d2']);
  });

  it('signs out everywhere after confirming, then signs out here', async () => {
    const fixture = await render();

    fixture.componentInstance.confirmSignOutEverywhere();

    expect(service.signOutEverywhere).toHaveBeenCalled();
    expect(auth.logout).toHaveBeenCalled();
  });

  it('stays signed in when signing out everywhere fails', async () => {
    service.signOutEverywhere = vi.fn(() => throwError(() => new Error('down')));
    const fixture = await render();

    fixture.componentInstance.confirmSignOutEverywhere();

    expect(auth.logout).not.toHaveBeenCalled();
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error' }));
  });
});
