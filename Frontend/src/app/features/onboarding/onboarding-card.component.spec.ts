import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideRouter } from '@angular/router';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { OnboardingCardComponent } from './onboarding-card.component';
import { OnboardingService } from './onboarding.service';
import { OnboardingDto } from '../../core/models/onboarding.model';
import { AuthService } from '../../core/auth/auth.service';
import { EmbeddedService } from '../../core/services/embedded.service';
import { UserProfileDrawerService } from '../../core/services/user-profile-drawer.service';

describe('OnboardingCardComponent', () => {
  const nothingDone: OnboardingDto = { hasPasskey: false, hasPush: false, hasProfilePicture: false, hasCalendarFeed: false, dismissed: false };
  let service: { get: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };
  let currentUser: ReturnType<typeof signal<{ id: string; roles: string[]; disabledFeatures?: string[] } | null>>;
  let drawer: UserProfileDrawerService;

  function render(options: { embedded?: boolean; inPage?: boolean } = {}) {
    TestBed.configureTestingModule({
      imports: [OnboardingCardComponent, NoopAnimationsModule],
      providers: [
        provideRouter([]),
        { provide: OnboardingService, useValue: service },
        { provide: AuthService, useValue: { currentUser } },
        { provide: EmbeddedService, useValue: { isEmbedded: options.embedded ?? false } },
      ],
    });
    drawer = TestBed.inject(UserProfileDrawerService);
    const fixture = TestBed.createComponent(OnboardingCardComponent);
    if (options.inPage) fixture.componentRef.setInput('inPage', true);
    fixture.detectChanges();
    return fixture;
  }

  const text = (fixture: ReturnType<typeof render>) => (fixture.nativeElement as HTMLElement).textContent ?? '';

  beforeEach(() => {
    service = { get: vi.fn(() => of(nothingDone)), dismiss: vi.fn(() => of(void 0)) };
    currentUser = signal<{ id: string; roles: string[]; disabledFeatures?: string[] } | null>({ id: 'me', roles: ['User'] });
  });

  it('lists the four steps for a new member, linking to the right places', () => {
    const fixture = render();
    const el = fixture.nativeElement as HTMLElement;

    expect(text(fixture)).toContain('Aan de slag');
    expect(text(fixture)).toContain('0 van 4 gedaan');
    const hrefs = Array.from(el.querySelectorAll('a')).map(a => a.getAttribute('href'));
    expect(hrefs).toEqual(['/settings?tab=security', '/settings', '/events?calendar=1']);
    expect(el.querySelector('button.w-full')?.textContent).toContain('Kies een profielfoto');
  });

  it('drops the calendar step while events are switched off', () => {
    currentUser.set({ id: 'me', roles: ['User'], disabledFeatures: ['events'] });
    const fixture = render();

    expect(text(fixture)).toContain('0 van 3 gedaan');
    const hrefs = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('a')).map(a => a.getAttribute('href'));
    expect(hrefs).toEqual(['/settings?tab=security', '/settings']);
  });

  it('ticks the steps that are done', () => {
    service.get.mockReturnValue(of({ ...nothingDone, hasPasskey: true, hasCalendarFeed: true }));
    const fixture = render();

    expect(text(fixture)).toContain('2 van 4 gedaan');
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('.pi-check-circle').length).toBe(2);
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('a').length).toBe(1);
  });

  it('hides when everything is done', () => {
    service.get.mockReturnValue(of({ hasPasskey: true, hasPush: true, hasProfilePicture: true, hasCalendarFeed: true, dismissed: false }));

    expect(text(render())).not.toContain('Aan de slag');
  });

  it('hides when dismissed on another device', () => {
    service.get.mockReturnValue(of({ ...nothingDone, dismissed: true }));

    expect(text(render())).not.toContain('Aan de slag');
  });

  it('dismisses: hides at once and tells the API', () => {
    const fixture = render();

    fixture.componentInstance.dismiss();
    fixture.detectChanges();

    expect(service.dismiss).toHaveBeenCalledTimes(1);
    expect(text(fixture)).not.toContain('Aan de slag');
  });

  it('is not shown to kiosk accounts, guests or inside the app, and does not call the API', () => {
    currentUser.set({ id: 'kiosk', roles: ['User', 'Kiosk'] });
    expect(text(render())).not.toContain('Aan de slag');
    TestBed.resetTestingModule();

    currentUser.set({ id: 'guest', roles: ['Guest'] });
    expect(text(render())).not.toContain('Aan de slag');
    TestBed.resetTestingModule();

    currentUser.set({ id: 'me', roles: ['User'] });
    expect(text(render({ embedded: true }))).not.toContain('Aan de slag');

    expect(service.get).not.toHaveBeenCalled();
  });

  it('loads once the user is known', () => {
    currentUser.set(null);
    const fixture = render();
    expect(service.get).not.toHaveBeenCalled();

    currentUser.set({ id: 'me', roles: ['User'] });
    fixture.detectChanges();

    expect(service.get).toHaveBeenCalledTimes(1);
    expect(text(fixture)).toContain('Aan de slag');
  });

  it('opens the own profile for the picture step and checks again when it closes', () => {
    const fixture = render();
    service.get.mockReturnValue(of({ ...nothingDone, hasProfilePicture: true }));

    fixture.componentInstance.openProfile();
    fixture.detectChanges();
    expect(drawer.selectedUserId()).toBe('me');

    drawer.close();
    fixture.detectChanges();

    expect(service.get).toHaveBeenCalledTimes(2);
    expect(text(fixture)).toContain('1 van 4 gedaan');
  });

  it('stays hidden when the API fails', () => {
    service.get.mockReturnValue(throwError(() => new Error('offline')));

    expect(text(render())).not.toContain('Aan de slag');
  });

  it('on the Ontdek page: shows even when dismissed or done, without a close button', () => {
    service.get.mockReturnValue(of({ hasPasskey: true, hasPush: true, hasProfilePicture: true, hasCalendarFeed: true, dismissed: true }));
    const fixture = render({ inPage: true });

    expect(text(fixture)).toContain('4 van 4 gedaan');
    expect((fixture.nativeElement as HTMLElement).querySelector('p-button')).toBeNull();
  });
});
