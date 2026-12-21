import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideRouter } from '@angular/router';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { describe, expect, it } from 'vitest';
import { Subject } from 'rxjs';
import EventsComponent from './events.component';
import { EventService } from './services/event.service';
import { AuthService } from '../../core/auth/auth.service';
import { EventDto, PaginationObject } from '../../core/models/event.model';
import { UserProfileDrawerService } from '../../core/services/user-profile-drawer.service';
import { EventPollService } from './services/event-poll.service';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { MessageService } from '@openng/optimus-ui/api';

function event(id: string, imageUrl: string | null, end: string): EventDto {
  return {
    id, title: `Event ${id}`, description: '', imageUrl,
    startDateTime: end, endDateTime: end, creatorName: 'x', creatorId: 'x', createdOn: end,
    acceptedUsers: [], declinedUsers: [],
  } as EventDto;
}

describe('EventsComponent', () => {
  it('shows each event image once, in its own card, also after switching to all events', () => {
    let response = new Subject<PaginationObject<EventDto>>();
    TestBed.configureTestingModule({
      imports: [EventsComponent, NoopAnimationsModule],
      providers: [
        provideRouter([]),
        // Signed out: no calendar feed or polls, which would need their own services.
        { provide: AuthService, useValue: { isAuthenticated: () => false, currentUser: signal(null) } },
        { provide: EventService, useValue: { getEvents: () => (response = new Subject()) } },
        { provide: UserProfileDrawerService, useValue: { open: () => undefined } },
      ],
    });
    const fixture = TestBed.createComponent(EventsComponent);
    const load = (items: EventDto[]) => {
      fixture.detectChanges();
      response.next({ items, totalCount: items.length } as PaginationObject<EventDto>);
      fixture.detectChanges();
    };
    load([event('a', '/api/v1/blob/event/image/1', '2099-01-01T12:00:00Z')]);

    // "Alle": the list reloads with a past event behind it.
    fixture.componentInstance.futureOnly = false;
    fixture.componentInstance.loadEvents();
    load([
      event('a', '/api/v1/blob/event/image/1', '2099-01-01T12:00:00Z'),
      event('b', '/api/v1/blob/event/image/2', '2020-01-01T12:00:00Z'),
    ]);

    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('.p-dataview-header')).toBeNull();
    const sources = Array.from(root.querySelectorAll('img')).map(img => img.getAttribute('src'));
    expect(sources).toEqual(['/api/v1/blob/event/image/1', '/api/v1/blob/event/image/2']);
  });

  it('links each card from its title, shows a date block without an image and no paginator for one page', () => {
    const getEvents = vi.fn(() => of({ items: [event('c', null, '2099-01-09T10:00:00')], totalCount: 1 } as PaginationObject<EventDto>));
    TestBed.configureTestingModule({
      imports: [EventsComponent, NoopAnimationsModule],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { isAuthenticated: () => false, currentUser: signal(null) } },
        { provide: EventService, useValue: { getEvents } },
        { provide: UserProfileDrawerService, useValue: { open: () => undefined } },
      ],
    });
    const fixture = TestBed.createComponent(EventsComponent);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;

    const link = root.querySelector<HTMLAnchorElement>('a.card-link');
    expect(link?.getAttribute('href')).toBe('/events/c');
    expect(link?.textContent?.trim()).toBe('Event c');
    expect(root.querySelector('.date-cover')?.textContent).toContain('9');
    expect(root.querySelector('img')).toBeNull();
    expect(root.querySelector('.p-paginator')).toBeNull();

    // "Komend" / "Alles" chips reload from the first page
    const chips = Array.from(root.querySelectorAll<HTMLButtonElement>('.filter-chip'));
    expect(chips.map(c => c.textContent?.trim())).toEqual(['Komend', 'Alles']);
    chips[1].click();
    fixture.detectChanges();
    expect(getEvents).toHaveBeenLastCalledWith(0, 12, false);
    expect(fixture.componentInstance.futureOnly).toBe(false);
  });

  it('puts the calendar feed and a new poll under the "..." menu for members', () => {
    const getCalendarFeed = vi.fn(() => of({ path: '/api/v1/Events/feed/x.ics' }));
    TestBed.configureTestingModule({
      imports: [EventsComponent, NoopAnimationsModule],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { isAuthenticated: () => true, currentUser: signal({ id: 'u', roles: ['User'] }) } },
        { provide: EventService, useValue: { getEvents: () => of({ items: [], totalCount: 0 }), getCalendarFeed } },
        { provide: EventPollService, useValue: { getPolls: () => of({ items: [], totalCount: 0 }) } },
        { provide: MessageService, useValue: { add: vi.fn() } },
        { provide: UserProfileDrawerService, useValue: { open: () => undefined } },
      ],
    });
    const fixture = TestBed.createComponent(EventsComponent);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const items = fixture.componentInstance.actionItems();

    expect(items.map((i) => i.label)).toEqual(['Abonneren in agenda', 'Nieuwe peiling']);
    expect(items[1].routerLink).toBe('/events/polls/new');
    expect(root.querySelector('p-button[icon="pi pi-ellipsis-v"]')).toBeTruthy();
    // No open polls: no polls section and no separate calendar button.
    expect(root.textContent).not.toContain('Peilingen');
    expect(root.textContent).not.toContain('Abonneren in agenda');

    items[0].command?.({});
    expect(getCalendarFeed).toHaveBeenCalled();
  });

  it('offers no new poll while date polls are switched off', () => {
    const getCalendarFeed = vi.fn(() => of({ path: '/api/v1/Events/feed/x.ics' }));
    TestBed.configureTestingModule({
      imports: [EventsComponent, NoopAnimationsModule],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { isAuthenticated: () => true, currentUser: signal({ id: 'u', roles: ['User'], disabledFeatures: ['eventPolls'] }) } },
        { provide: EventService, useValue: { getEvents: () => of({ items: [], totalCount: 0 }), getCalendarFeed } },
        { provide: EventPollService, useValue: { getPolls: () => of({ items: [], totalCount: 0 }) } },
        { provide: MessageService, useValue: { add: vi.fn() } },
        { provide: UserProfileDrawerService, useValue: { open: () => undefined } },
      ],
    });
    const fixture = TestBed.createComponent(EventsComponent);
    fixture.detectChanges();
    const items = fixture.componentInstance.actionItems();

    expect(items.map((i) => i.label)).toEqual(['Abonneren in agenda']);
    expect((fixture.nativeElement as HTMLElement).textContent).not.toContain('Peilingen');
    expect(fixture.componentInstance.canPoll()).toBe(false);
  });
});
