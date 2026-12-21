import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideRouter } from '@angular/router';
import { BottomTabBarComponent } from './bottom-tab-bar.component';
import { AuthService } from '../../core/auth/auth.service';
import { NotificationService } from '../../core/services/notification.service';
import { NotificationDrawerService } from '../../core/services/notification-drawer.service';

interface TestUser { roles: string[]; membershipPending?: boolean; disabledFeatures?: string[] }

function render(user: TestUser | null, unread = 0) {
  const drawer = new NotificationDrawerService();
  TestBed.configureTestingModule({
    imports: [BottomTabBarComponent],
    providers: [
      provideRouter([]),
      { provide: AuthService, useValue: { currentUser: signal(user) } },
      { provide: NotificationService, useValue: { unreadCount: signal(unread) } },
      { provide: NotificationDrawerService, useValue: drawer },
    ],
  });
  const fixture = TestBed.createComponent(BottomTabBarComponent);
  fixture.detectChanges();
  return { fixture, root: fixture.nativeElement as HTMLElement, drawer };
}

describe('BottomTabBarComponent (render)', () => {
  it('shows the five tabs for a member', () => {
    const { root } = render({ roles: ['User'] });

    const nav = root.querySelector('nav');
    expect(nav?.getAttribute('aria-label')).toBe('Hoofdmenu');
    const labels = [...root.querySelectorAll('.tab')].map(tab => tab.textContent?.trim());
    expect(labels).toEqual(['Bestellen', 'Saldo', 'Evenementen', 'Meldingen', 'Meer']);
    expect(root.querySelector('a[href="/orders/saldo"]')).not.toBeNull();
  });

  it('leaves Evenementen out while events are switched off', () => {
    const { root } = render({ roles: ['User'], disabledFeatures: ['events'] });

    const labels = [...root.querySelectorAll('.tab')].map(tab => tab.textContent?.trim());
    expect(labels).toEqual(['Bestellen', 'Saldo', 'Meldingen', 'Meer']);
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

  it('shows the unread count on Meldingen and opens the drawer', () => {
    const { root, drawer } = render({ roles: ['Admin'] }, 12);

    const button = root.querySelector<HTMLButtonElement>('button[aria-haspopup="dialog"]')!;
    expect(button.getAttribute('aria-label')).toBe('Meldingen, 12 ongelezen');
    expect(button.querySelector('.badge')?.textContent).toBe('9+');

    button.click();
    expect(drawer.drawerVisible()).toBe(true);
  });

  it('has no badge without unread notifications', () => {
    const { root } = render({ roles: ['Reviewer'] });

    expect(root.querySelector('.badge')).toBeNull();
    expect(root.querySelector('button[aria-haspopup="dialog"]')?.getAttribute('aria-label')).toBe('Meldingen');
  });

  it('asks the layout to open the menu on Meer', () => {
    const { fixture, root } = render({ roles: ['User'] });
    let opened = false;
    fixture.componentInstance.moreClicked.subscribe(() => (opened = true));

    root.querySelector<HTMLButtonElement>('button[aria-haspopup="menu"]')!.click();

    expect(opened).toBe(true);
  });
});
