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
});
