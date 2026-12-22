import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideRouter } from '@angular/router';
import { BottomTabBarComponent } from './bottom-tab-bar.component';
import { AuthService } from '../../core/auth/auth.service';
import { NotificationService } from '../../core/services/notification.service';

interface TestUser { roles: string[]; membershipPending?: boolean; disabledFeatures?: string[] }

function render(user: TestUser | null, unread = 0) {
  TestBed.configureTestingModule({
    imports: [BottomTabBarComponent],
    providers: [
      provideRouter([]),
      { provide: AuthService, useValue: { currentUser: signal(user) } },
      { provide: NotificationService, useValue: { unreadCount: signal(unread) } },
    ],
  });
  const fixture = TestBed.createComponent(BottomTabBarComponent);
  fixture.detectChanges();
  return { fixture, root: fixture.nativeElement as HTMLElement };
}

describe('BottomTabBarComponent (render)', () => {
  it('shows the five tabs for a member', () => {
    const { root } = render({ roles: ['User'] });

    const nav = root.querySelector('nav');
    expect(nav?.getAttribute('aria-label')).toBe('Hoofdmenu');
    const labels = [...root.querySelectorAll('.tab')].map(tab => tab.textContent?.trim());
    expect(labels).toEqual(['Bestellen', 'Saldo', 'Evenementen', 'Profiel', 'Meer']);
    expect(root.querySelector('a[href="/orders/saldo"]')).not.toBeNull();
    expect(root.querySelector('a[href="/profile"]')).not.toBeNull();
  });

  it('leaves Evenementen out while events are switched off', () => {
    const { root } = render({ roles: ['User'], disabledFeatures: ['events'] });

    const labels = [...root.querySelectorAll('.tab')].map(tab => tab.textContent?.trim());
    expect(labels).toEqual(['Bestellen', 'Saldo', 'Profiel', 'Meer']);
  });

  it.each([
    ['signed out', null],
    ['a kiosk', { roles: ['Kiosk'] }],
    ['a kiosk that is also a member', { roles: ['User', 'Kiosk'] }],
    ['a pending guest', { roles: ['Guest'], membershipPending: true }],
  ])('is hidden for %s', (_name, user) => {
    const { root } = render(user as TestUser | null);

    expect(root.querySelector('nav')).toBeNull();
  });

  it('shows the unread count on Profiel, where the notifications open', () => {
    const { root } = render({ roles: ['Admin'] }, 12);

    const profile = root.querySelector<HTMLAnchorElement>('a[href="/profile"]')!;
    expect(profile.getAttribute('aria-label')).toBe('Profiel, 12 ongelezen meldingen');
    expect(profile.querySelector('.badge')?.textContent).toBe('9+');
  });

  it('has no badge without unread notifications', () => {
    const { root } = render({ roles: ['Reviewer'] });

    expect(root.querySelector('.badge')).toBeNull();
    expect(root.querySelector('a[href="/profile"]')?.getAttribute('aria-label')).toBe('Profiel');
  });

  it('links Meer to the Meer page', () => {
    const { root } = render({ roles: ['User'] });

    expect(root.querySelector('a[href="/more"]')?.textContent?.trim()).toBe('Meer');
  });

});
