import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { MessageService } from '@openng/optimus-ui/api';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import PendingComponent from './pending.component';
import { AuthService } from '../../core/auth/auth.service';

describe('PendingComponent', () => {
  function create(pendingAfterCheck: boolean, embedded = false) {
    const auth = {
      isEmbedded: embedded,
      reloadCurrentUser: vi.fn(() => of({ membershipPending: pendingAfterCheck })),
      refreshTokens: vi.fn(() => of({})),
      logout: vi.fn(),
    };
    const messages = { add: vi.fn() };
    TestBed.configureTestingModule({
      imports: [PendingComponent],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: auth },
        { provide: MessageService, useValue: messages },
      ],
    });
    const router = TestBed.inject(Router);
    vi.spyOn(router, 'navigate').mockResolvedValue(true);
    const fixture = TestBed.createComponent(PendingComponent);
    fixture.detectChanges();
    const component = fixture.componentInstance;
    const element = fixture.nativeElement as HTMLElement;
    return { component, element, auth, router, messages };
  }

  it('renders the waiting page with a logout button on the website', () => {
    const { element } = create(true);
    expect(element.querySelector('h1')?.textContent?.trim()).toBeTruthy();
    expect(element.querySelector('.pi-sign-out')).not.toBeNull();
  });

  it('leaves the logout to the app when embedded', () => {
    const { element } = create(true, true);
    expect(element.querySelector('.pi-sign-out')).toBeNull();
  });

  it('says so when the account still waits', () => {
    const { component, router, messages } = create(true);
    component.check();
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'info' }));
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('reports a failed check', () => {
    const { component, auth, router, messages } = create(true);
    auth.reloadCurrentUser.mockReturnValue(throwError(() => new Error('offline')));
    component.check();
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error' }));
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('refreshes the token and opens the POS once approved', () => {
    const { component, auth, router } = create(false);
    component.check();
    expect(auth.refreshTokens).toHaveBeenCalled();
    expect(router.navigate).toHaveBeenCalledWith(['/pos']);
  });

  it('still opens the POS when the token refresh fails', () => {
    const { component, auth, router } = create(false);
    auth.refreshTokens.mockReturnValue(throwError(() => new Error('x')));
    component.check();
    expect(router.navigate).toHaveBeenCalledWith(['/pos']);
  });

  it('leaves the tokens to the app when embedded', () => {
    const { component, auth, router } = create(false, true);
    component.check();
    expect(auth.refreshTokens).not.toHaveBeenCalled();
    expect(router.navigate).toHaveBeenCalledWith(['/pos']);
  });

  it('checks again quietly on coming back, at most every 15 seconds, and continues once approved', () => {
    const { auth, router, messages } = create(true);
    window.dispatchEvent(new Event('focus'));
    window.dispatchEvent(new Event('focus'));
    expect(auth.reloadCurrentUser).toHaveBeenCalledTimes(1);
    expect(messages.add).not.toHaveBeenCalled();
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('opens the POS when the quiet check finds the account approved', () => {
    const { auth, router } = create(false);
    document.dispatchEvent(new Event('visibilitychange'));
    expect(auth.reloadCurrentUser).toHaveBeenCalledTimes(1);
    expect(auth.refreshTokens).toHaveBeenCalled();
    expect(router.navigate).toHaveBeenCalledWith(['/pos']);
  });

  it('keeps quiet when the quiet check fails', () => {
    const { component, auth, messages } = create(true);
    auth.reloadCurrentUser.mockReturnValue(throwError(() => new Error('offline')));
    component.checkQuietly();
    expect(messages.add).not.toHaveBeenCalled();
  });
});
