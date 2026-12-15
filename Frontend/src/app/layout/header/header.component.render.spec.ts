import { TestBed } from '@angular/core/testing';
import { Component, signal } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { Observable, of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { HeaderComponent } from './header.component';
import { AuthService } from '../../core/auth/auth.service';
import { NotificationService } from '../../core/services/notification.service';
import { UserProfileDrawerService } from '../../core/services/user-profile-drawer.service';

@Component({ template: '' })
class Blank {}

describe('HeaderComponent (render)', () => {
  function render(roles: string[] | null, unreadCount: () => Observable<number> = () => of(0)) {
    const currentUser = signal<{ id: string; roles: string[]; saldo: number } | null>(
      roles ? { id: 'me', roles, saldo: 3 } : null,
    );
    TestBed.configureTestingModule({
      imports: [HeaderComponent, NoopAnimationsModule],
      providers: [
        provideRouter([{ path: '**', component: Blank }]),
        {
          provide: AuthService,
          useValue: {
            currentUser,
            isInitialized: signal(true),
            isAuthenticated: () => !!currentUser(),
            refreshCurrentUser: vi.fn(),
          },
        },
        {
          provide: NotificationService,
          useValue: { unreadCount: signal(0), fetchUnreadCount: vi.fn(unreadCount), getNotifications: vi.fn(() => of([])) },
        },
        { provide: HttpClient, useValue: { get: vi.fn(() => of({ items: [] })) } },
        { provide: UserProfileDrawerService, useValue: { open: vi.fn() } },
      ],
    });
    const fixture = TestBed.createComponent(HeaderComponent);
    fixture.detectChanges();
    return { fixture, root: fixture.nativeElement as HTMLElement };
  }

  it('shows the site search to members', () => {
    const { fixture, root } = render(['User']);
    expect(fixture.componentInstance.canSearch()).toBe(true);
    expect(root.querySelector('app-site-search')).not.toBeNull();
  });

  it('shows the site search to admins', () => {
    const { fixture } = render(['Admin']);
    expect(fixture.componentInstance.canSearch()).toBe(true);
  });

  it('hides the site search from kiosk accounts', () => {
    const { fixture, root } = render(['Kiosk']);
    expect(fixture.componentInstance.canSearch()).toBe(false);
    expect(root.querySelector('app-site-search')).toBeNull();
  });

  it('has no site search when signed out', () => {
    const { fixture, root } = render(null);
    expect(fixture.componentInstance.canSearch()).toBe(false);
    expect(root.querySelector('app-site-search')).toBeNull();
  });

  it('keeps a failed unread count out of the error handler', () => {
    // SSSKL-FRONTEND-4: the API answered 403 while the App Service was stopped; the bare subscribe() made it unhandled.
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    const failure = new HttpErrorResponse({ status: 403, url: '/api/v1/notifications/unread-count' });

    expect(() => render(['User'], () => throwError(() => failure))).not.toThrow();
    expect(warn).toHaveBeenCalledWith(expect.stringContaining('unread notification count'), failure);
    warn.mockRestore();
  });
});
