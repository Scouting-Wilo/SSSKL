import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { MessageService } from '@openng/optimus-ui/api';
import { TodayStripComponent, TODAY_DISMISSED_KEY } from './today-strip.component';
import { joinNames } from '../../core/services/birthday.service';
import { TodayService } from './services/today.service';
import { TodayDto } from '../../core/models/today.model';
import { EventDto } from '../../core/models/event.model';
import { EventPollDto } from '../../core/models/event-poll.model';
import { EventService } from '../events/services/event.service';
import { AuthService } from '../../core/auth/auth.service';
import { EmbeddedService } from '../../core/services/embedded.service';

describe('TodayStripComponent', () => {
  const inHours = (h: number) => new Date(Date.now() + h * 3_600_000).toISOString();
  const event = (overrides: Partial<EventDto> = {}): EventDto => ({
    id: 'e1', title: 'Kerstborrel', description: '', startDateTime: inHours(2), endDateTime: inHours(5),
    creatorName: 'Sanne', creatorId: 'c', createdOn: inHours(-48), acceptedUsers: [], declinedUsers: [],
    userResponse: null, locationName: 'Clubhuis', ...overrides,
  });
  const poll = (overrides: Partial<EventPollDto> = {}): EventPollDto => ({
    id: 'p1', title: 'Weekend weg', description: '', creatorId: 'c', creatorName: 'Sanne', createdOn: inHours(-24),
    deadline: inHours(30), requiredRoles: [], isClosed: false, votingClosed: false, canManage: false,
    hasAnswered: false, respondentCount: 3, options: [], ...overrides,
  });

  let today: TodayDto;
  let todayService: { get: ReturnType<typeof vi.fn> };
  let events: { rsvp: ReturnType<typeof vi.fn> };
  let messages: { add: ReturnType<typeof vi.fn> };
  let currentUser: ReturnType<typeof signal<{ id: string; roles: string[] } | null>>;

  function render(options: { embedded?: boolean } = {}) {
    TestBed.configureTestingModule({
      imports: [TodayStripComponent],
      providers: [
        provideRouter([]),
        { provide: TodayService, useValue: todayService },
        { provide: EventService, useValue: events },
        { provide: MessageService, useValue: messages },
        { provide: AuthService, useValue: { currentUser } },
        { provide: EmbeddedService, useValue: { isEmbedded: options.embedded ?? false } },
      ],
    });
    const fixture = TestBed.createComponent(TodayStripComponent);
    fixture.detectChanges();
    return fixture;
  }

  const el = (fixture: { nativeElement: unknown }) => fixture.nativeElement as HTMLElement;

  beforeEach(() => {
    localStorage.clear();
    today = { date: '2026-12-18', events: [event()], openPolls: [poll()] };
    todayService = { get: vi.fn(() => of(today)) };
    events = { rsvp: vi.fn(() => of(void 0)) };
    messages = { add: vi.fn() };
    currentUser = signal<{ id: string; roles: string[] } | null>({ id: 'me', roles: ['User'] });
  });

  it('shows today\'s event and the open poll, linking to both', () => {
    const fixture = render();
    const text = el(fixture).textContent ?? '';

    expect(text).toContain('Vandaag');
    expect(text).toContain('Kerstborrel');
    expect(text).toContain('Clubhuis');
    expect(text).toContain('Kom je?');
    expect(text).toContain('Weekend weg');
    const hrefs = Array.from(el(fixture).querySelectorAll('a')).map(a => a.getAttribute('href'));
    expect(hrefs).toEqual(['/events/e1', '/events/polls/p1']);
  });

  it('shows the RSVP when given and says "Nu" for a running event', () => {
    today.events = [event({ userResponse: 'Accepted' as EventDto['userResponse'], startDateTime: inHours(-1) })];
    const fixture = render();
    const text = el(fixture).textContent ?? '';

    expect(text).toContain('Je bent erbij');
    expect(text).toContain('Nu');
    expect(text).not.toContain('Kom je?');
  });

  it('answers the RSVP right on the strip', () => {
    const fixture = render();
    const buttons = Array.from(el(fixture).querySelectorAll('button')).filter(b => b.textContent?.includes('Ik kom'));
    buttons[0].click();
    fixture.detectChanges();

    expect(events.rsvp).toHaveBeenCalledWith('e1', 'Accepted');
    expect(el(fixture).textContent).toContain('Je bent erbij');
  });

  it('shows the API\'s message when the RSVP fails', () => {
    events.rsvp.mockReturnValue(throwError(() => ({ error: { detail: 'Het evenement is vol' } })));
    const fixture = render();
    fixture.componentInstance.respond(today.events[0], 'Accepted');

    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ detail: 'Het evenement is vol' }));
    expect(fixture.componentInstance.answering()).toBeNull();
  });

  it('congratulates today\'s birthdays, also with nothing else on', () => {
    today = { date: '2026-12-18', events: [], openPolls: [], birthdays: [
      { userId: 's', name: 'Sanne B', profilePictureUrl: null },
      { userId: 'b', name: 'Bram V', profilePictureUrl: null },
    ] };
    const fixture = render();

    expect(el(fixture).textContent).toContain('Gefeliciteerd, Sanne B en Bram V!');
  });

  it('congratulates you on your own birthday', () => {
    today = { date: '2026-12-18', events: [], openPolls: [], birthdays: [{ userId: 'me', name: 'Ricardo', profilePictureUrl: null }] };
    const fixture = render();

    expect(el(fixture).textContent).toContain('Gefeliciteerd met je verjaardag!');
  });

  it('joins names the Dutch way', () => {
    expect(joinNames(['A'])).toBe('A');
    expect(joinNames(['A', 'B', 'C'])).toBe('A, B en C');
  });

  it('hides until tomorrow once dismissed', () => {
    const fixture = render();
    fixture.componentInstance.dismiss('2026-12-18');
    fixture.detectChanges();

    expect(el(fixture).querySelector('.today-strip')).toBeNull();
    expect(localStorage.getItem(TODAY_DISMISSED_KEY + 'me')).toBe('2026-12-18');
  });

  it('shows again on a new day after being dismissed yesterday', () => {
    localStorage.setItem(TODAY_DISMISSED_KEY + 'me', '2026-12-17');
    expect(el(render()).querySelector('.today-strip')).toBeTruthy();
  });

  it('stays hidden on the day it was dismissed', () => {
    localStorage.setItem(TODAY_DISMISSED_KEY + 'me', '2026-12-18');
    expect(el(render()).querySelector('.today-strip')).toBeNull();
  });

  it('shows nothing when there is nothing today', () => {
    today = { date: '2026-12-18', events: [], openPolls: [] };
    expect(el(render()).querySelector('.today-strip')).toBeNull();
  });

  it('is not shown to kiosk accounts or inside the app, and does not ask the API', () => {
    currentUser.set({ id: 'kiosk', roles: ['User', 'Kiosk'] });
    expect(el(render()).querySelector('.today-strip')).toBeNull();
    expect(todayService.get).not.toHaveBeenCalled();
  });

  it('is not shown inside the mobile app', () => {
    expect(el(render({ embedded: true })).querySelector('.today-strip')).toBeNull();
  });

  it('shows nothing when the API fails', () => {
    todayService.get.mockReturnValue(throwError(() => new Error('offline')));
    expect(el(render()).querySelector('.today-strip')).toBeNull();
  });
});
