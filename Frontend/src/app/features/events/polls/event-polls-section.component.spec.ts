import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { EventPollsSectionComponent } from './event-polls-section.component';
import { EventPollService } from '../services/event-poll.service';
import { EventPollDto } from '../../../core/models/event-poll.model';

const base = { canManage: false, isClosed: false, votingClosed: false, hasAnswered: false, eventId: null, respondentCount: 0 };

describe('EventPollsSectionComponent', () => {
  let service: { getPolls: ReturnType<typeof vi.fn> };

  function create() {
    TestBed.configureTestingModule({
      imports: [EventPollsSectionComponent],
      providers: [provideRouter([]), { provide: EventPollService, useValue: service }],
    });
    const fixture = TestBed.createComponent(EventPollsSectionComponent);
    fixture.detectChanges();
    return fixture;
  }

  it('lists open polls, and closed ones only on request', () => {
    const polls = [
      { ...base, id: 'open', title: 'Open' },
      { ...base, id: 'closed', title: 'Dicht', isClosed: true, votingClosed: true, eventId: 'e1' },
      // Closed, but the organiser still has to plan the event.
      { ...base, id: 'to-plan', title: 'Plannen', isClosed: true, votingClosed: true, canManage: true },
    ];
    service = { getPolls: vi.fn(() => of({ items: polls, totalCount: 3 })) };
    const fixture = create();
    const section = fixture.componentInstance;
    expect(section.visiblePolls().map((p) => p.id)).toEqual(['open', 'to-plan']);
    expect(section.closedCount()).toBe(1);
    section.showClosed.set(true);
    expect(section.visiblePolls().length).toBe(3);
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Dicht');
  });

  it('labels each poll by its state', () => {
    service = { getPolls: vi.fn(() => of({ items: [], totalCount: 0 })) };
    const section = create().componentInstance;
    const p = (o: Partial<EventPollDto>) => ({ ...base, ...o }) as EventPollDto;
    expect(section.statusOf(p({ eventId: 'e1' }))).toBe('Evenement aangemaakt');
    expect(section.statusOf(p({ votingClosed: true }))).toBe('Gesloten');
    expect(section.statusOf(p({ hasAnswered: true }))).toBe('Ingevuld');
    expect(section.statusOf(p({}))).toBe('Nog niet ingevuld');
    expect(section.needsAnswer(p({}))).toBe(true);
  });

  it('stays hidden when the polls cannot be loaded', () => {
    service = { getPolls: vi.fn(() => throwError(() => new Error('x'))) };
    const fixture = create();
    expect(fixture.componentInstance.loaded()).toBe(true);
    expect(fixture.nativeElement.querySelector('section')).toBeNull();
  });

  it('stays hidden without an open poll, also when closed ones exist', () => {
    const closed = { ...base, id: 'closed', title: 'Dicht', isClosed: true, votingClosed: true, eventId: 'e1' };
    service = { getPolls: vi.fn(() => of({ items: [closed], totalCount: 1 })) };
    const fixture = create();
    expect(fixture.componentInstance.activeCount()).toBe(0);
    expect(fixture.nativeElement.querySelector('section')).toBeNull();
    expect(fixture.nativeElement.textContent).not.toContain('Peilingen');
  });

  it('shows the section, without a create button, when a poll is open', () => {
    service = { getPolls: vi.fn(() => of({ items: [{ ...base, id: 'open', title: 'Open' }], totalCount: 1 })) };
    const fixture = create();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('section')).toBeTruthy();
    expect(el.textContent).toContain('Open');
    expect(el.textContent).not.toContain('Nieuwe peiling');
  });
});
