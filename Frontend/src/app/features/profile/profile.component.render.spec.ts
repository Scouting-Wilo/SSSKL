import { registerLocaleData } from '@angular/common';
import localeNl from '@angular/common/locales/nl';
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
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

function render(user: TestUser, unread = 0) {
  const drawer = { open: vi.fn() };
  const achievements = { getAchievementEntries: vi.fn().mockReturnValue(of([])) };
  TestBed.configureTestingModule({
    imports: [ProfileComponent],
    providers: [
      provideRouter([]),
      MessageService,
      ConfirmationService,
      { provide: AuthService, useValue: { currentUser: signal(user), updateMe: vi.fn(), reloadCurrentUser: vi.fn() } },
      { provide: NotificationService, useValue: { unreadCount: signal(unread) } },
      { provide: NotificationDrawerService, useValue: drawer },
      { provide: HttpClient, useValue: { get: vi.fn().mockReturnValue(of({ id: user.id, fullName: user.fullName, description: '<p>Hoi</p>' })) } },
      { provide: ApplicationUserService, useValue: { getUserStats: vi.fn().mockReturnValue(of({ userId: user.id, totalOrders: 42, currentStreak: 3 })) } },
      { provide: AchievementService, useValue: achievements },
    ],
  });
  TestBed.overrideComponent(ProfileComponent, { remove: { imports: [OnboardingCardComponent] }, add: { imports: [OnboardingCardStub] } });
  const fixture = TestBed.createComponent(ProfileComponent);
  fixture.detectChanges();
  return { fixture, root: fixture.nativeElement as HTMLElement, drawer, achievements };
}

const member: TestUser = { id: 'u1', fullName: 'Anna de Vries', userName: 'anna', saldo: -2.5, roles: ['User'] };

describe('ProfileComponent (render)', () => {
  it('shows the name, numbers and the about text', () => {
    const { root } = render(member);

    expect(root.textContent).toContain('Anna de Vries');
    expect(root.textContent).toContain('@anna');
    expect(root.textContent).toContain('42');
    expect(root.textContent).toContain('Hoi');
    expect(root.querySelector('.negative')).not.toBeNull();
  });

  it('opens the notifications from the Meldingen card with the unread count', () => {
    const { root, drawer } = render(member, 3);

    const card = [...root.querySelectorAll('button')].find(b => b.textContent?.includes('Meldingen'))!;
    expect(card.textContent).toContain('3');
    card.click();
    expect(drawer.open).toHaveBeenCalled();
  });

  it('links to the own pages and leaves Achievements out while switched off', () => {
    const { root, achievements } = render({ ...member, disabledFeatures: ['achievements'] });

    const links = [...root.querySelectorAll('a')].map(a => a.getAttribute('href'));
    expect(links).toEqual(expect.arrayContaining(['/orders/personal', '/stats', '/settings']));
    expect(links).not.toContain('/achievements');
    expect(achievements.getAchievementEntries).not.toHaveBeenCalled();
  });
});
