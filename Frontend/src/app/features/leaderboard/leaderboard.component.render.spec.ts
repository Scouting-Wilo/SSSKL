import { TestBed, ComponentFixture } from '@angular/core/testing';
import { signal } from '@angular/core';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import LeaderboardComponent from './leaderboard.component';
import { LeaderboardService } from './services/leaderboard.service';
import { ProductService } from '../pos/services/product.service';
import { AuthService } from '../../core/auth/auth.service';
import { UserProfileDrawerService } from '../../core/services/user-profile-drawer.service';

describe('LeaderboardComponent (rendered)', () => {
  let fixture: ComponentFixture<LeaderboardComponent>;
  let leaderboard: Record<string, ReturnType<typeof vi.fn>>;
  let drawer: { open: ReturnType<typeof vi.fn> };
  const el = () => fixture.nativeElement as HTMLElement;

  const entries = [
    { position: 1, fullName: 'Anna Bakker', productName: 'Bier', amount: 9, userId: 'u1' },
    { position: 2, fullName: 'Ik Zelf', productName: 'Bier', amount: 4, userId: 'me' },
  ];

  function create(authenticated = true) {
    leaderboard = {
      getLeaderboard: vi.fn(() => of([entries[0]])),
      getMonthlyLeaderboard: vi.fn(() => of(entries)),
      get12HourLeaderboard: vi.fn(() => of(entries)),
    };
    drawer = { open: vi.fn() };
    TestBed.configureTestingModule({
      imports: [LeaderboardComponent],
      providers: [
        { provide: LeaderboardService, useValue: leaderboard },
        { provide: ProductService, useValue: { getProducts: () => of([{ id: 'p1', name: 'Bier' }]) } },
        { provide: AuthService, useValue: { currentUser: signal({ id: 'me' }), isAuthenticated: () => authenticated } },
        { provide: UserProfileDrawerService, useValue: drawer },
      ],
    });
    fixture = TestBed.createComponent(LeaderboardComponent);
    fixture.detectChanges();
  }

  it('starts on the last 12 hours and highlights the signed-in member', () => {
    create();
    expect(leaderboard['get12HourLeaderboard']).toHaveBeenCalledWith('p1');
    expect(leaderboard['getMonthlyLeaderboard']).not.toHaveBeenCalled();

    const rows = el().querySelectorAll('.rank-row');
    expect(rows.length).toBe(2);
    expect(rows[1].classList).toContain('is-me');
    expect(rows[1].getAttribute('aria-current')).toBe('true');
    expect(rows[1].textContent).toContain('Jij');
    expect(rows[0].getAttribute('aria-current')).toBeNull();
  });

  it('switches the period with the chips', () => {
    create();
    const chip = Array.from(el().querySelectorAll<HTMLButtonElement>('.filter-chip')).find(b => b.textContent?.includes('Altijd'))!;
    chip.click();
    fixture.detectChanges();

    expect(leaderboard['getLeaderboard']).toHaveBeenCalledWith('p1');
    expect(el().querySelectorAll('.rank-row').length).toBe(1);
    expect(chip.getAttribute('aria-pressed')).toBe('true');
  });

  it('opens a profile from a name button', () => {
    create();
    el().querySelector<HTMLButtonElement>('.rank-row button.member-link')!.click();
    expect(drawer.open).toHaveBeenCalledWith('u1');
  });

  it('shows plain names to visitors who are signed out', () => {
    create(false);
    expect(el().querySelector('.rank-row button')).toBeNull();
    expect(el().textContent).toContain('Anna Bakker');
  });

  it('shows a retry when the ranking fails to load, and recovers', () => {
    create();
    leaderboard['getMonthlyLeaderboard'].mockReturnValue(throwError(() => new Error('x')));
    fixture.componentInstance.setPeriod('month');
    fixture.detectChanges();
    expect(el().textContent).toContain('Laden is mislukt');

    leaderboard['getMonthlyLeaderboard'].mockReturnValue(of(entries));
    el().querySelector<HTMLButtonElement>('app-load-error button')!.click();
    fixture.detectChanges();
    expect(el().querySelectorAll('.rank-row').length).toBe(2);
  });
});
