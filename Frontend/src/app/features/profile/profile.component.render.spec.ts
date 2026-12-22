import { registerLocaleData } from '@angular/common';
import localeNl from '@angular/common/locales/nl';
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Observable, of, throwError } from 'rxjs';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { HttpClient } from '@angular/common/http';
import ProfileComponent from './profile.component';
import { AuthService } from '../../core/auth/auth.service';
import { NotificationService } from '../../core/services/notification.service';
import { NotificationDrawerService } from '../../core/services/notification-drawer.service';
import { ApplicationUserService } from '../users/services/application-user.service';
import { AchievementService } from '../achievements/services/achievement.service';
import { OnboardingCardComponent } from '../onboarding/onboarding-card.component';

registerLocaleData(localeNl, 'nl-NL');

@Component({ selector: 'app-onboarding-card', template: '' })
class OnboardingCardStub {}

interface TestUser { id: string; fullName: string; userName: string; saldo: number; roles: string[]; disabledFeatures?: string[] }

interface Options {
  unread?: number;
  profile?: Observable<unknown>;
  stats?: Observable<unknown>;
  entries?: Observable<unknown>;
}

function render(user: TestUser, options: Options = {}) {
  const drawer = { open: vi.fn() };
  const achievements = { getAchievementEntries: vi.fn().mockReturnValue(options.entries ?? of([])) };
  const auth = {
    currentUser: signal(user),
    updateMe: vi.fn().mockReturnValue(of({})),
    reloadCurrentUser: vi.fn().mockReturnValue(of(user)),
    uploadProfilePicture: vi.fn().mockReturnValue(of({})),
    deleteProfilePicture: vi.fn().mockReturnValue(of({})),
    logout: vi.fn(),
  };
  const http = {
    get: vi.fn().mockReturnValue(options.profile ?? of({ id: user.id, fullName: user.fullName, description: '<p>Hoi</p>', profilePictureUrl: '/api/v1/blob/p.png' })),
  };
  const users = { getUserStats: vi.fn().mockReturnValue(options.stats ?? of({ userId: user.id, totalOrders: 42, currentStreak: 3 })) };
  TestBed.configureTestingModule({
    imports: [ProfileComponent],
    providers: [
      provideRouter([]),
      MessageService,
      ConfirmationService,
      { provide: AuthService, useValue: auth },
      { provide: NotificationService, useValue: { unreadCount: signal(options.unread ?? 0) } },
      { provide: NotificationDrawerService, useValue: drawer },
      { provide: HttpClient, useValue: http },
      { provide: ApplicationUserService, useValue: users },
      { provide: AchievementService, useValue: achievements },
    ],
  });
  TestBed.overrideComponent(ProfileComponent, { remove: { imports: [OnboardingCardComponent] }, add: { imports: [OnboardingCardStub] } });
  const fixture = TestBed.createComponent(ProfileComponent);
  fixture.detectChanges();
  const messages = vi.spyOn(fixture.debugElement.injector.get(MessageService), 'add');
  const confirmation = vi.spyOn(fixture.debugElement.injector.get(ConfirmationService), 'confirm');
  const root = fixture.nativeElement as HTMLElement;
  const button = (text: string) => [...root.querySelectorAll('button')].find(b => b.textContent?.includes(text));
  return { fixture, root, drawer, achievements, auth, http, messages, confirmation, button };
}

const member: TestUser = { id: 'u1', fullName: 'Anna de Vries', userName: 'anna', saldo: -2.5, roles: ['User'] };

function pickFile(root: HTMLElement, file: File | null) {
  const input = root.querySelector<HTMLInputElement>('input[type="file"]')!;
  Object.defineProperty(input, 'files', { value: file ? [file] : [], configurable: true });
  input.dispatchEvent(new Event('change'));
}

describe('ProfileComponent (render)', () => {
  it('shows the name, numbers, picture and the about text', () => {
    const { root } = render(member);

    expect(root.textContent).toContain('Anna de Vries');
    expect(root.textContent).toContain('@anna');
    expect(root.textContent).toContain('42');
    expect(root.textContent).toContain('Hoi');
    expect(root.querySelector('.negative')).not.toBeNull();
    expect(root.querySelector('img')?.getAttribute('src')).toContain('/api/v1/blob/p.png');
  });

  it('shows initials and dashes when the profile and stats fail to load', () => {
    const { root } = render(member, { profile: throwError(() => new Error('x')), stats: throwError(() => new Error('x')) });

    expect(root.querySelector('.avatar')?.textContent).toContain('A');
    expect(root.textContent).toContain('–');
    expect(root.textContent).toContain('nog niets over jezelf');
  });

  it('opens the notifications from the Meldingen card with the unread count', () => {
    const { button, drawer } = render(member, { unread: 3 });

    const card = button('Meldingen')!;
    expect(card.textContent).toContain('3');
    card.click();
    expect(drawer.open).toHaveBeenCalled();
  });

  it.each([
    [0, 'Geen nieuwe meldingen'],
    [1, '1 nieuwe melding'],
    [12, '9+'],
  ])('summarises %i unread notifications', (unread, text) => {
    const { button } = render(member, { unread });

    expect(button('Meldingen')!.textContent).toContain(text);
  });

  it('shows the newest achievements first', () => {
    const { root } = render(member, {
      entries: of([
        { id: 'e1', achievementId: 'a1', achievementName: 'Oud', dateAdded: '2026-01-01', imageUrl: '/api/x.png' },
        { id: 'e2', achievementId: 'a2', achievementName: 'Nieuw', dateAdded: '2026-12-01' },
      ]),
    });

    const names = [...root.querySelectorAll('li .line-clamp-2')].map(e => e.textContent?.trim());
    expect(names).toEqual(['Nieuw', 'Oud']);
  });

  it('says so without achievements, also when they fail to load', () => {
    const { root } = render(member, { entries: throwError(() => new Error('x')) });

    expect(root.querySelector('li')).toBeNull();
  });

  it('links to the own pages and leaves Achievements out while switched off', () => {
    const { root, achievements } = render({ ...member, disabledFeatures: ['achievements'] });

    const links = [...root.querySelectorAll('a')].map(a => a.getAttribute('href'));
    expect(links).toEqual(expect.arrayContaining(['/orders/personal', '/stats', '/settings']));
    expect(links).not.toContain('/achievements');
    expect(achievements.getAchievementEntries).not.toHaveBeenCalled();
  });

  it('edits and saves the about text', () => {
    const { fixture, button, auth, root } = render(member);

    button('Bewerken')!.click();
    fixture.detectChanges();
    (fixture.componentInstance as unknown as { draft: string }).draft = '<p>Nieuw</p>';
    button('Opslaan')!.click();
    fixture.detectChanges();

    expect(auth.updateMe).toHaveBeenCalledWith({ description: '<p>Nieuw</p>' });
    expect(root.textContent).toContain('Nieuw');
    expect(button('Opslaan')).toBeUndefined();
  });

  it('cancels editing', () => {
    const { fixture, button, auth } = render(member);

    button('Bewerken')!.click();
    fixture.detectChanges();
    button('Annuleren')!.click();
    fixture.detectChanges();

    expect(auth.updateMe).not.toHaveBeenCalled();
    expect(button('Bewerken')).toBeDefined();
  });

  it('keeps the editor open and warns when saving fails', () => {
    const { fixture, button, auth, messages } = render(member);
    auth.updateMe.mockReturnValue(throwError(() => new Error('x')));

    button('Bewerken')!.click();
    fixture.detectChanges();
    button('Opslaan')!.click();
    fixture.detectChanges();

    expect(messages).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error' }));
    expect(button('Opslaan')).toBeDefined();
  });

  it('uploads a new picture and reloads', () => {
    const { root, auth, http } = render(member);
    const file = new File(['x'], 'me.png', { type: 'image/png' });

    pickFile(root, null);
    expect(auth.uploadProfilePicture).not.toHaveBeenCalled();

    pickFile(root, file);
    expect(auth.uploadProfilePicture).toHaveBeenCalledWith('', file);
    expect(auth.reloadCurrentUser).toHaveBeenCalled();
    expect(http.get).toHaveBeenCalledTimes(2);
  });

  it('warns when the upload fails', () => {
    const { root, auth, messages } = render(member);
    auth.uploadProfilePicture.mockReturnValue(throwError(() => new Error('x')));

    pickFile(root, new File(['x'], 'me.png', { type: 'image/png' }));

    expect(messages).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error' }));
  });

  it('removes the picture after confirming, and warns when that fails', () => {
    const { button, auth, confirmation, messages } = render(member);
    confirmation.mockImplementation(c => { c.accept?.(); return undefined as never; });

    button('Foto verwijderen')!.click();
    expect(auth.deleteProfilePicture).toHaveBeenCalled();
    expect(auth.reloadCurrentUser).toHaveBeenCalled();

    auth.deleteProfilePicture.mockReturnValue(throwError(() => new Error('x')));
    button('Foto verwijderen')!.click();
    expect(messages).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error' }));
  });

  it('signs out', () => {
    const { button, auth } = render(member);

    button('Uitloggen')!.click();

    expect(auth.logout).toHaveBeenCalled();
  });
});
