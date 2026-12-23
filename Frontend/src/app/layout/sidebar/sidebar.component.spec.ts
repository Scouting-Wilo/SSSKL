import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { SidebarComponent } from './sidebar.component';
import { AuthService } from '../../core/auth/auth.service';
import { UserProfileDrawerService } from '../../core/services/user-profile-drawer.service';

describe('SidebarComponent', () => {
  let component: SidebarComponent;
  let fixture: any;
  let http: { get: ReturnType<typeof vi.fn> };
  let drawerService: { open: ReturnType<typeof vi.fn> };
  let currentUser: ReturnType<typeof signal<any>>;
  let initialized: ReturnType<typeof signal<boolean>>;

  function create() {
    TestBed.configureTestingModule({
      imports: [SidebarComponent],
      providers: [
        {
          provide: AuthService,
          useValue: { currentUser, isInitialized: initialized, isAuthenticated: () => !!currentUser() },
        },
        { provide: HttpClient, useValue: http },
        { provide: UserProfileDrawerService, useValue: drawerService },
      ],
    });
    TestBed.overrideComponent(SidebarComponent, { set: { template: '' } });
    fixture = TestBed.createComponent(SidebarComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  }

  const labels = () => component.items().map((group) => group.label);
  const links = () => component.items().flatMap((group) => group.items?.map((i) => i.routerLink) ?? []);

  beforeEach(() => {
    http = { get: vi.fn(() => of({ items: [] })) };
    drawerService = { open: vi.fn() };
    currentUser = signal<any>(null);
    initialized = signal(true);
  });

  it('shows the public menu to anonymous visitors', () => {
    create();
    expect(links()).toEqual(['/', '/leaderboard']);
    expect(component.canAccessQuotes()).toBe(false);
    expect(http.get).not.toHaveBeenCalled();
  });

  it('shows only the pending page, about and settings while the account waits for approval', () => {
    currentUser.set({ id: 'u1', roles: ['Guest'], membershipPending: true });
    create();
    expect(links()).toEqual(['/pending', '/about', '/settings']);
  });

  it('shows quotes when the quotes API is accessible', () => {
    currentUser.set({ id: 'u1', roles: ['User'] });
    create();
    expect(http.get).toHaveBeenCalledWith('/api/v1/quote', { params: { skip: '0', take: '1' } });
    expect(component.canAccessQuotes()).toBe(true);
    expect(links()).toContain('/quotes');
    expect(links()).not.toContain('/admin/orders');
  });

  it('lists the Jaaroverzicht while members can open it, not for an admin preview or kiosks', () => {
    let status: unknown = { available: true, year: 2026, isPreview: false };
    http.get.mockImplementation((url: string) => of(url === '/api/v1/yearinreview' ? status : { items: [] }));
    currentUser.set({ id: 'u1', roles: ['User'] });
    create();
    expect(http.get).toHaveBeenCalledWith('/api/v1/yearinreview');
    const entry = component.items()[0].items?.find((i) => i.routerLink === '/jaaroverzicht');
    expect(entry?.label).toBe('Jaaroverzicht 2026');

    TestBed.resetTestingModule();
    status = { available: true, year: 2026, isPreview: true };
    currentUser.set({ id: 'u1', roles: ['Admin'] });
    create();
    expect(links()).not.toContain('/jaaroverzicht');

    TestBed.resetTestingModule();
    http.get.mockClear();
    currentUser.set({ id: 'k', roles: ['Kiosk'] });
    create();
    expect(http.get).not.toHaveBeenCalledWith('/api/v1/yearinreview');
  });

  it('leaves out the pages of switched-off features', () => {
    http.get.mockImplementation((url: string) =>
      of(url === '/api/v1/yearinreview' ? { available: true, year: 2026, isPreview: false } : { items: [] }));
    currentUser.set({ id: 'u1', roles: ['Admin'], disabledFeatures: ['quotes', 'events', 'achievements', 'saldoTransfers', 'yearInReview', 'productWishes', 'giftDraws'] });
    create();
    for (const link of ['/quotes', '/events', '/achievements', '/admin/achievements', '/orders/transfer', '/jaaroverzicht', '/product-wishes', '/lootjes']) {
      expect(links()).not.toContain(link);
    }
    expect(links()).toContain('/leaderboard');
    expect(links()).toContain('/admin/global-settings');
  });

  it('hides quotes when the user is not allowed to see them', () => {
    http.get.mockReturnValue(throwError(() => ({ status: 403 })));
    currentUser.set({ id: 'u1', roles: ['User'] });
    create();
    expect(component.canAccessQuotes()).toBe(false);
    expect(links()).not.toContain('/quotes');
  });

  it('keeps quotes available on other errors', () => {
    http.get.mockReturnValue(throwError(() => ({ status: 0 })));
    currentUser.set({ id: 'u1', roles: [] });
    create();
    expect(component.canAccessQuotes()).toBe(true);
  });

  it('waits for auth to initialise before probing quotes', () => {
    initialized.set(false);
    currentUser.set({ id: 'u1', roles: [] });
    create();
    expect(http.get).not.toHaveBeenCalled();
  });

  it('shows the orders admin item to kiosks and the full admin menu to admins', () => {
    currentUser.set({ id: 'k', roles: ['Kiosk'] });
    create();
    expect(links()).toContain('/admin/orders');
    expect(links()).not.toContain('/admin/users');

    currentUser.set({ id: 'a', roles: ['Admin'] });
    fixture.detectChanges();
    expect(links()).toContain('/admin/users');
    expect(links()).toContain('/admin/global-settings');
    expect(labels()).toHaveLength(2);
  });

  it('opens the own profile page and closes the sidebar', () => {
    create();
    const navigate = vi.spyOn(component.router, 'navigate').mockResolvedValue(true);
    const closed = vi.fn();
    component.closed.subscribe(closed);

    component.openOwnProfile();
    expect(navigate).not.toHaveBeenCalled();

    currentUser.set({ id: 'u1', roles: [] });
    component.openOwnProfile();
    expect(navigate).toHaveBeenCalledWith(['/profile']);
    expect(closed).toHaveBeenCalled();
    expect(drawerService.open).not.toHaveBeenCalled();
  });

  it('shows the admin to-do counts on the admin entries', () => {
    http.get.mockImplementation((url: string) =>
      url.includes('admin/todo')
        ? of({ total: 7, pendingAccounts: 2, openCorrections: 1, lowStockProducts: 150, openProductWishes: 0, membersBelowMinimum: 0 })
        : of({ items: [] }),
    );
    currentUser.set({ id: 'a', roles: ['Admin'], disabledFeatures: [] });
    create();

    const items = component.items().flatMap((group) => group.items ?? []);
    const badge = (link: string) => items.find((i) => i.routerLink === link)?.badge;
    expect(badge('/admin/todo')).toBe('7');
    expect(badge('/admin/users')).toBe('2');
    expect(badge('/admin/orders')).toBe('1');
    expect(badge('/admin/products')).toBe('99+');
    expect(items.some((i) => i.routerLink === '/admin/treasury')).toBe(true);
  });

  it('shows no counts and no to-do entry to members', () => {
    currentUser.set({ id: 'm', roles: ['User'], disabledFeatures: [] });
    create();
    expect(links()).not.toContain('/admin/todo');
    expect(http.get).not.toHaveBeenCalledWith('/api/v1/admin/todo');
  });
});
