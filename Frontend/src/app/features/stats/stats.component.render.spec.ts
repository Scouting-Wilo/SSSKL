import { TestBed, ComponentFixture } from '@angular/core/testing';
import { signal } from '@angular/core';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { BehaviorSubject, of, throwError } from 'rxjs';
import { MessageService } from '@openng/optimus-ui/api';
import { vi } from 'vitest';
import { StatsComponent } from './stats.component';
import { AuthService } from '../../core/auth/auth.service';
import { AchievementService } from '../achievements/services/achievement.service';
import { ApplicationUserService } from '../users/services/application-user.service';
import { UrlService } from '../../core/services/url.service';
import { YearInReviewService } from '../year-in-review/services/year-in-review.service';

describe('StatsComponent (rendered)', () => {
  let fixture: ComponentFixture<StatsComponent>;
  let userService: any;
  let entries: any[];
  let query: BehaviorSubject<any>;
  let roles: string[];
  let disabledFeatures: string[];
  let yearInReview: { status: ReturnType<typeof signal<any>>; getReview: ReturnType<typeof vi.fn> };

  const stats = {
    totalOrders: 4,
    totalItemsBought: 9,
    totalSpent: 12.5,
    totalTopUp: 20,
    maxSingleTopUp: 10,
    maxOrdersPerHour: 2,
    quoteCount: 1,
    quoteVotesGiven: 2,
    quoteVotesReceived: 3,
    reactionCount: 4,
    currentStreak: 3,
    membershipStartDate: '2025-01-01T00:00:00Z',
    minMinutesBetweenOrders: 5,
    minMinutesBetweenTopUp: 7,
    lastActivityDate: '2026-01-01T10:00:00Z',
    lastOrderDate: '0001-01-01T00:00:00',
    lastTopUpDate: null,
    lastStatsRecalculatedAt: '2026-01-02T10:00:00Z',
  } as any;

  function create() {
    TestBed.configureTestingModule({
      imports: [StatsComponent],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { currentUser: signal<any>({ id: 'me', roles, disabledFeatures }) } },
        { provide: ApplicationUserService, useValue: userService },
        { provide: AchievementService, useValue: { getAchievementEntries: vi.fn(() => of(entries)) } },
        { provide: MessageService, useValue: { add: vi.fn() } },
        { provide: UrlService, useValue: { resolveApiUrl: (u: string | null | undefined) => (u ? `https://api${u}` : undefined) } },
        { provide: ActivatedRoute, useValue: { queryParamMap: query, snapshot: { queryParamMap: query.value } } },
        { provide: YearInReviewService, useValue: yearInReview },
      ],
    });
    fixture = TestBed.createComponent(StatsComponent);
    fixture.detectChanges();
  }

  const text = () => (fixture.nativeElement as HTMLElement).textContent ?? '';

  beforeEach(() => {
    userService = {
      getUserStats: vi.fn(() => of(stats)),
      getUser: vi.fn(() => of({ fullName: 'Jan Jansen' })),
      recalculateUserStats: vi.fn(() => of(stats)),
    };
    entries = [
      { id: 'e1', achievementId: 'a1', achievementName: 'Met plaatje', imageUrl: '/img/a1' },
      { id: 'e2', achievementId: 'a2', achievementName: 'Zonder plaatje', imageUrl: null },
    ];
    query = new BehaviorSubject(convertToParamMap({}));
    roles = ['User'];
    disabledFeatures = [];
    yearInReview = {
      status: signal<any>(null),
      getReview: vi.fn(() => of({
        year: 2026, displayName: 'Ik', totalOrders: 30, totalItems: 77, totalSpent: 99.5, totalTopUp: 120, activeDays: 21,
        topProducts: [{ name: 'Cola', items: 40, spent: 40 }], longestStreak: 5, busiestEvening: { date: '2026-03-07', items: 9, spent: 12 },
        eventsAttended: 4, bestQuote: null, rank: 2, rankOf: 30,
      })),
    };
  });

  const chip = (label: string) => Array.from((fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('.filter-chip'))
    .find(b => b.textContent?.trim() === label);

  it('switches to this year\'s numbers, loading them once', () => {
    create();
    expect(yearInReview.getReview).not.toHaveBeenCalled();
    chip('Dit jaar')!.click();
    fixture.detectChanges();
    expect(yearInReview.getReview).toHaveBeenCalledWith(new Date().getFullYear());
    expect(text()).toContain('Dit jaar in cijfers');
    expect(text()).toContain('Cola');
    expect(text()).toContain('#2 van 30');
    expect(text()).not.toContain('Jaaroverzicht 2026');

    chip('Altijd')!.click();
    fixture.detectChanges();
    chip('Dit jaar')!.click();
    fixture.detectChanges();
    expect(yearInReview.getReview).toHaveBeenCalledTimes(1);
  });

  it('links to the Jaaroverzicht while it is open, and says so when the year fails to load', () => {
    yearInReview.status.set({ available: true, year: 2026, isPreview: false });
    create();
    chip('Dit jaar')!.click();
    fixture.detectChanges();
    expect(text()).toContain('Jaaroverzicht 2026');

    TestBed.resetTestingModule();
    yearInReview.getReview = vi.fn(() => throwError(() => new Error('x')));
    create();
    chip('Dit jaar')!.click();
    fixture.detectChanges();
    expect(text()).toContain('De cijfers van dit jaar konden niet worden geladen.');
  });

  it('has no year switch for another member or a kiosk', () => {
    roles = ['Kiosk'];
    create();
    expect(chip('Dit jaar')).toBeUndefined();
  });

  it('renders the own stats with records and achievements', () => {
    create();

    expect(text()).toContain('Mijn statistieken');
    expect(text()).not.toContain('Statistieken herberekenen');
    expect(text()).toContain('Totale bestellingen');
    expect(text()).toContain('Nog niet');
    expect(text()).toContain('Met plaatje');
    expect(text()).toContain('Zonder plaatje');
    expect((fixture.nativeElement as HTMLElement).querySelector('img')?.getAttribute('src')).toBe('https://api/img/a1');
  });

  it('leaves the achievements out while they are switched off', () => {
    disabledFeatures = ['achievements'];
    create();

    expect(text()).not.toContain('Met plaatje');
    expect((fixture.nativeElement as HTMLElement).querySelector('a[href="/achievements"]')).toBeNull();
  });

  it('renders the stats of another user without achievements', () => {
    entries = [];
    roles = ['Admin'];
    query.next(convertToParamMap({ userId: 'other' }));
    create();

    expect(text()).toContain('Gebruikersprofiel');
    expect(text()).toContain('Statistieken van Jan Jansen');
    expect(text()).toContain('Statistieken herberekenen');
    expect(text()).toContain('Nog geen achievements behaald.');
  });

  it('renders a message when the stats could not be loaded', () => {
    userService.getUserStats.mockImplementation(() => throwError(() => new Error('x')));
    create();

    expect(text()).toContain('Statistieken konden niet worden geladen.');
  });
});
