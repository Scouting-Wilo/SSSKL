import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { MessageService } from 'primeng/api';
import { of } from 'rxjs';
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
    const router = { navigate: vi.fn(() => Promise.resolve(true)) };
    const messages = { add: vi.fn() };
    TestBed.configureTestingModule({
      imports: [PendingComponent],
      providers: [
        { provide: AuthService, useValue: auth },
        { provide: Router, useValue: router },
        { provide: MessageService, useValue: messages },
      ],
    });
    TestBed.overrideComponent(PendingComponent, { set: { template: '' } });
    const component = TestBed.createComponent(PendingComponent).componentInstance;
    return { component, auth, router, messages };
  }

  it('says so when the account still waits', () => {
    const { component, router, messages } = create(true);
    component.check();
    expect(messages.add).toHaveBeenCalled();
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('refreshes the token and opens the POS once approved', () => {
    const { component, auth, router } = create(false);
    component.check();
    expect(auth.refreshTokens).toHaveBeenCalled();
    expect(router.navigate).toHaveBeenCalledWith(['/pos']);
  });

  it('leaves the tokens to the app when embedded', () => {
    const { component, auth, router } = create(false, true);
    component.check();
    expect(auth.refreshTokens).not.toHaveBeenCalled();
    expect(router.navigate).toHaveBeenCalledWith(['/pos']);
  });
});
