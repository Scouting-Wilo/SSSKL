import { TestBed } from '@angular/core/testing';
import { LOCALE_ID } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeNl from '@angular/common/locales/nl';
import { ActivatedRoute, Router, provideRouter } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { of, throwError } from 'rxjs';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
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

  function create(options: { render?: boolean } = {}) {
    TestBed.configureTestingModule({
      imports: [EventPollDetailComponent],
      providers: [
        { provide: LOCALE_ID, useValue: 'nl-NL' },
        { provide: EventPollService, useValue: service },
        options.render ? provideRouter([]) : { provide: Router, useValue: router },
        { provide: MessageService, useValue: messages },
        { provide: ConfirmationService, useValue: { confirm: (c: { accept?: () => void }) => c.accept?.() } },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: { get: () => 'p1' } } } },
      ],
    });
    if (options.render) {
      router.navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true) as never;
    } else {
      TestBed.overrideComponent(EventPollDetailComponent, { set: { template: '' } });
    }
    const fixture = TestBed.createComponent(EventPollDetailComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    return fixture;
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
  it('reports other load failures', () => {
    service['getPoll'].mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500 })));
    create();
    expect(component.notFound()).toBe(false);
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error' }));
  });

  it('reports failed closing and deleting', () => {
    service['close'].mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500 })));
    service['deletePoll'].mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500 })));
    create();
    component.openClose();
    component.confirmClose();
    expect(component.closing()).toBe(false);
    component.deletePoll();
    expect(messages.add).toHaveBeenCalledTimes(2);
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('maps answers to tag colours and lists names', () => {
    create();
    expect(component.severityOf('Yes')).toBe('success');
    expect(component.severityOf('Maybe')).toBe('warn');
    expect(component.severityOf('No')).toBe('danger');
    expect(component.names([{ userName: 'jan' }, { userName: 'piet' }])).toBe('jan, piet');
  });

  describe('rendered', () => {
    const users = (...names: string[]) => names.map((userName) => ({ userId: userName, userName }));

    it('shows an open poll with its deadline, answers per date and the manage buttons', () => {
      service['getPoll'].mockReturnValue(of(poll({
        description: 'Wie kookt er?',
        deadline: '2026-12-15T12:00:00Z',
        options: [
          { id: 'o1', startDateTime: '2026-12-18T18:00:00Z', endDateTime: '2026-12-19T01:00:00Z', yesCount: 1, maybeCount: 1, noCount: 1,
            yesUsers: users('jan'), maybeUsers: users('piet'), noUsers: users('klaas'), userAnswer: 'Yes' },
          { id: 'o2', startDateTime: '2026-12-19T18:00:00Z', yesCount: 2, maybeCount: 0, noCount: 0, yesUsers: users('jan', 'piet'), maybeUsers: [], noUsers: [] },
        ],
      })));
      const fixture = create({ render: true });
      const el: HTMLElement = fixture.nativeElement;

      expect(el.querySelector('h1')?.textContent).toContain('Kerstdiner');
      expect(el.textContent).toContain('Wie kookt er?');
      expect(el.textContent).toContain('jan, piet');
      expect(el.textContent).toContain('klaas');
      expect(el.querySelectorAll('li')).toHaveLength(2);
      expect(component.status()).toBe(component.ls.t().poll_open);

      component.openClose();
      fixture.detectChanges();
      expect(document.body.textContent).toContain(component.ls.t().poll_close_title);
      fixture.destroy();
    });

    it('shows a poll whose voting closed and one with its event', () => {
      service['getPoll'].mockReturnValue(of(poll({ deadline: '2026-12-01T12:00:00Z', votingClosed: true, canManage: false })));
      let fixture = create({ render: true });
      expect((fixture.nativeElement as HTMLElement).textContent).toContain(component.ls.t().poll_deadline_passed);
      fixture.destroy();

      TestBed.resetTestingModule();
      service['getPoll'].mockReturnValue(of(poll({ isClosed: true, votingClosed: true, chosenOptionId: 'o1', eventId: 'e1' })));
      fixture = create({ render: true });
      const el: HTMLElement = fixture.nativeElement;
      expect(el.textContent).toContain(component.ls.t().poll_view_event);
      expect(el.querySelector('.option-chosen')).not.toBeNull();
      expect(component.status()).toBe(component.ls.t().poll_event_created);
    });

    it('offers to plan the event of a closed poll', () => {
      service['getPoll'].mockReturnValue(of(poll({ isClosed: true, votingClosed: true, chosenOptionId: 'o2' })));
      const fixture = create({ render: true });
      expect(component.status()).toBe(component.ls.t().poll_closed);
      expect((fixture.nativeElement as HTMLElement).textContent).toContain(component.ls.t().poll_create_event);
    });

    it('shows not found', () => {
      service['getPoll'].mockReturnValue(throwError(() => new HttpErrorResponse({ status: 404 })));
      const fixture = create({ render: true });
      expect((fixture.nativeElement as HTMLElement).textContent).toContain(component.ls.t().poll_not_found);
      expect(component.status()).toBe('');
    });
  });
});
