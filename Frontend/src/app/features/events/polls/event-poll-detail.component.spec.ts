import { TestBed } from '@angular/core/testing';
import { LOCALE_ID } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeNl from '@angular/common/locales/nl';
import { ActivatedRoute, Router } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { of, throwError } from 'rxjs';
import { MessageService } from 'primeng/api';
import { vi } from 'vitest';
import EventPollDetailComponent from './event-poll-detail.component';
import { EventPollService } from '../services/event-poll.service';
import { EventPollDto } from '../../../core/models/event-poll.model';

function poll(overrides: Partial<EventPollDto> = {}): EventPollDto {
  return {
    id: 'p1',
    title: 'Kerstdiner',
    description: '',
    creatorId: 'jan-id',
    creatorName: 'Jan',
    createdOn: '2026-12-01T10:00:00Z',
    requiredRoles: [],
    isClosed: false,
    votingClosed: false,
    canManage: true,
    hasAnswered: false,
    respondentCount: 2,
    options: [
      { id: 'o1', startDateTime: '2026-12-18T18:00:00Z', yesCount: 1, maybeCount: 0, noCount: 1, yesUsers: [], maybeUsers: [], noUsers: [] },
      { id: 'o2', startDateTime: '2026-12-19T18:00:00Z', yesCount: 2, maybeCount: 0, noCount: 0, yesUsers: [], maybeUsers: [], noUsers: [] },
    ],
    ...overrides,
  } as EventPollDto;
}

registerLocaleData(localeNl);

describe('EventPollDetailComponent', () => {
  let component: EventPollDetailComponent;
  let service: Record<string, ReturnType<typeof vi.fn>>;
  let router: { navigate: ReturnType<typeof vi.fn> };
  let messages: { add: ReturnType<typeof vi.fn> };

  function create() {
    TestBed.configureTestingModule({
      imports: [EventPollDetailComponent],
      providers: [
        { provide: LOCALE_ID, useValue: 'nl-NL' },
        { provide: EventPollService, useValue: service },
        { provide: Router, useValue: router },
        { provide: MessageService, useValue: messages },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: { get: () => 'p1' } } } },
      ],
    });
    TestBed.overrideComponent(EventPollDetailComponent, { set: { template: '' } });
    const fixture = TestBed.createComponent(EventPollDetailComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  }

  beforeEach(() => {
    service = {
      getPoll: vi.fn(() => of(poll())),
      answer: vi.fn(() => of(poll({ hasAnswered: true }))),
      close: vi.fn(() => of(poll({ isClosed: true, votingClosed: true, chosenOptionId: 'o2' }))),
      deletePoll: vi.fn(() => of(undefined)),
    };
    router = { navigate: vi.fn() };
    messages = { add: vi.fn() };
  });

  it('loads the poll and marks the date with the most yes answers', () => {
    create();
    expect(component.poll()?.title).toBe('Kerstdiner');
    const [o1, o2] = component.poll()!.options;
    expect(component.isBest(o1)).toBe(false);
    expect(component.isBest(o2)).toBe(true);
  });

  it('shows not found on a 404', () => {
    service['getPoll'].mockReturnValue(throwError(() => new HttpErrorResponse({ status: 404 })));
    create();
    expect(component.notFound()).toBe(true);
  });

  it('sends an answer and shows the poll the API returns', () => {
    create();
    component.answer(component.poll()!.options[0], 'Maybe');
    expect(service['answer']).toHaveBeenCalledWith('p1', 'o1', 'Maybe');
    expect(component.poll()?.hasAnswered).toBe(true);
    expect(component.busyOption()).toBeNull();
  });

  it('does not resend the answer you already gave', () => {
    create();
    component.answer({ ...component.poll()!.options[0], userAnswer: 'Yes' }, 'Yes');
    expect(service['answer']).not.toHaveBeenCalled();
  });

  it('reloads after a 409 (the poll closed meanwhile)', () => {
    service['answer'].mockReturnValue(
      throwError(() => new HttpErrorResponse({ status: 409, error: { detail: 'Gesloten' } })),
    );
    create();
    component.answer(component.poll()!.options[0], 'Yes');
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ detail: 'Gesloten' }));
    expect(service['getPoll']).toHaveBeenCalledTimes(2);
  });

  it('preselects the best date when closing, and closes on the picked one', () => {
    create();
    component.openClose();
    expect(component.closeChoice.value).toBe('o2');
    expect(component.closeVisible()).toBe(true);
    component.confirmClose();
    expect(service['close']).toHaveBeenCalledWith('p1', 'o2');
    expect(component.closeVisible()).toBe(false);
    expect(component.poll()?.isClosed).toBe(true);
  });

  it('opens the event form for the poll', () => {
    create();
    component.createEvent();
    expect(router.navigate).toHaveBeenCalledWith(['/events/new'], { queryParams: { pollId: 'p1' } });
  });

  it('deletes after confirming and goes back to the events', () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    create();
    component.deletePoll();
    expect(service['deletePoll']).toHaveBeenCalledWith('p1');
    expect(router.navigate).toHaveBeenCalledWith(['/events']);
  });

  it('formats a date with an end on the same day as a time range', () => {
    create();
    const text = component.dateText({
      ...component.poll()!.options[0],
      startDateTime: '2026-12-18T18:00:00',
      endDateTime: '2026-12-18T21:00:00',
    });
    expect(text).toMatch(/18 dec\.? 2026, 18:00 – 21:00$/);
  });
});
