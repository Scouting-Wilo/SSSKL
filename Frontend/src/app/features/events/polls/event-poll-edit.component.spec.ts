import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { MessageService } from '@openng/optimus-ui/api';
import { vi } from 'vitest';
import EventPollEditComponent from './event-poll-edit.component';
import { EventPollService } from '../services/event-poll.service';
import { RoleService } from '../../admin/services/role.service';

describe('EventPollEditComponent', () => {
  let component: EventPollEditComponent;
  let service: Record<string, ReturnType<typeof vi.fn>>;
  let router: { navigate: ReturnType<typeof vi.fn> };

  const existing = {
    id: 'p1',
    title: 'Kerstdiner',
    description: 'Wie kookt?',
    deadline: '2026-12-15T12:00:00Z',
    requiredRoles: ['Leiding'],
    isClosed: false,
    canManage: true,
    options: [
      { id: 'o1', startDateTime: '2026-12-18T18:00:00Z', endDateTime: null },
      { id: 'o2', startDateTime: '2026-12-19T18:00:00Z', endDateTime: '2026-12-19T22:00:00Z' },
    ],
  };

  let messages: { add: ReturnType<typeof vi.fn> };
  let roles: { getAllRoles: ReturnType<typeof vi.fn> };

  function create(id: string | null = null, options: { render?: boolean } = {}) {
    TestBed.configureTestingModule({
      imports: [EventPollEditComponent],
      providers: [
        { provide: EventPollService, useValue: service },
        { provide: RoleService, useValue: roles },
        options.render ? provideRouter([]) : { provide: Router, useValue: router },
        { provide: MessageService, useValue: messages },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: { get: () => id } } } },
      ],
    });
    if (options.render) {
      router.navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true) as never;
    } else {
      TestBed.overrideComponent(EventPollEditComponent, { set: { template: '' } });
    }
    const fixture = TestBed.createComponent(EventPollEditComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(() => {
    service = {
      getPoll: vi.fn(() => of(existing)),
      createPoll: vi.fn(() => of({ id: 'new-id' })),
      updatePoll: vi.fn(() => of({ id: 'p1' })),
    };
    router = { navigate: vi.fn() };
    messages = { add: vi.fn() };
    roles = { getAllRoles: vi.fn(() => of([{ name: 'Leiding' }])) };
  });

  it('starts a new poll with two empty dates and is invalid until filled in', () => {
    create();
    expect(component.options.length).toBe(2);
    expect(component.form.valid).toBe(false);
    expect(component.roles()).toEqual([{ name: 'Leiding' }]);
  });

  it('creates the poll with UTC times and opens it', () => {
    create();
    component.form.patchValue({ title: ' Kerstdiner ' });
    component.form.markAsDirty();
    expect(component.hasUnsavedChanges()).toBe(true);
    component.options.at(0).patchValue({ start: new Date('2026-12-18T18:00:00Z') });
    component.options.at(1).patchValue({
      start: new Date('2026-12-19T18:00:00Z'),
      end: new Date('2026-12-19T22:00:00Z'),
    });
    component.save();
    expect(service['createPoll']).toHaveBeenCalledWith({
      title: 'Kerstdiner',
      description: null,
      deadline: null,
      requiredRoles: [],
      options: [
        { id: null, startDateTime: '2026-12-18T18:00:00.000Z', endDateTime: null },
        { id: null, startDateTime: '2026-12-19T18:00:00.000Z', endDateTime: '2026-12-19T22:00:00.000Z' },
      ],
    });
    expect(router.navigate).toHaveBeenCalledWith(['/events/polls', 'new-id']);
    // Saved: opening the poll doesn't ask to discard anything.
    expect(component.hasUnsavedChanges()).toBe(false);
  });

  it('rejects an end before the start and the same date twice', () => {
    create();
    const date = new Date('2026-12-18T18:00:00Z');
    component.options.at(0).patchValue({ start: date, end: new Date('2026-12-18T17:00:00Z') });
    expect(component.options.at(0).errors?.['endBeforeStart']).toBe(true);
    component.options.at(0).patchValue({ end: null });
    component.options.at(1).patchValue({ start: new Date(date) });
    expect(component.options.errors?.['duplicate']).toBe(true);
  });

  it('keeps between 2 and 10 dates', () => {
    create();
    component.removeOption(0);
    expect(component.options.length).toBe(2);
    for (let i = 0; i < 20; i++) component.addOption();
    expect(component.options.length).toBe(10);
  });

  it('edits an existing poll, keeping the option ids', () => {
    create('p1');
    expect(component.form.value.title).toBe('Kerstdiner');
    expect(component.form.value.requiredRoles).toEqual(['Leiding']);
    component.save();
    const [id, save] = service['updatePoll'].mock.calls[0];
    expect(id).toBe('p1');
    expect(save.options.map((o: { id: string }) => o.id)).toEqual(['o1', 'o2']);
    expect(save.deadline).toBe('2026-12-15T12:00:00.000Z');
  });

  it('does not offer editing a closed poll', () => {
    service['getPoll'].mockReturnValue(of({ ...existing, isClosed: true }));
    create('p1');
    expect(component.closedMessage()).toBe(true);
  });
  it('marks everything touched instead of saving an invalid form', () => {
    create();
    component.save();
    expect(service['createPoll']).not.toHaveBeenCalled();
    expect(component.form.controls.title.touched).toBe(true);
  });

  it('shows the API\'s message when saving fails', () => {
    service['updatePoll'].mockReturnValue(throwError(() => new HttpErrorResponse({ status: 400, error: { detail: 'Te veel data' } })));
    create('p1');
    component.save();
    expect(component.saving()).toBe(false);
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error', detail: 'Te veel data' }));

    service['updatePoll'].mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500 })));
    component.save();
    expect(messages.add).toHaveBeenLastCalledWith(expect.objectContaining({ detail: component.ls.t().poll_save_failed }));
  });

  it('reports a failed load and works without roles', () => {
    service['getPoll'].mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500 })));
    roles.getAllRoles.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 403 })));
    create('p1');
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error' }));
    expect(component.roles()).toEqual([]);
  });

  it('removes a date when there are more than two', () => {
    create();
    component.addOption();
    component.removeOption(2);
    expect(component.options.length).toBe(2);
  });

  it('goes back to the poll or the events', () => {
    create();
    expect(component.backLink()).toEqual(['/events']);
    TestBed.resetTestingModule();
    create('p1');
    expect(component.backLink()).toEqual(['/events/polls', 'p1']);
  });

  describe('rendered', () => {
    it('renders a new poll form with its errors', () => {
      const fixture = create(null, { render: true });
      const el: HTMLElement = fixture.nativeElement;
      expect(el.querySelector('h1')?.textContent).toContain(component.ls.t().poll_new);
      expect(el.querySelectorAll('.option')).toHaveLength(2);

      const date = new Date('2026-12-18T18:00:00Z');
      component.options.at(0).patchValue({ start: date, end: new Date('2026-12-18T17:00:00Z') });
      component.options.at(1).patchValue({ start: new Date(date) });
      component.form.controls.title.markAsTouched();
      fixture.detectChanges();

      expect(el.textContent).toContain(component.ls.t().required);
      expect(el.textContent).toContain(component.ls.t().poll_option_end_before_start);

      component.options.at(0).patchValue({ end: null });
      fixture.detectChanges();
      expect(el.textContent).toContain(component.ls.t().poll_options_duplicate);
    });

    it('renders an existing poll and saves it', () => {
      const fixture = create('p1', { render: true });
      const el: HTMLElement = fixture.nativeElement;
      expect(el.querySelector('h1')?.textContent).toContain(component.ls.t().poll_edit);
      expect((el.querySelector('#poll-title') as HTMLInputElement).value).toBe('Kerstdiner');

      el.querySelector('form')!.dispatchEvent(new Event('submit'));

      expect(service['updatePoll']).toHaveBeenCalled();
      expect(router.navigate).toHaveBeenCalledWith(['/events/polls', 'p1']);
    });

    it('says a closed poll cannot be edited', () => {
      service['getPoll'].mockReturnValue(of({ ...existing, isClosed: true }));
      const fixture = create('p1', { render: true });
      expect((fixture.nativeElement as HTMLElement).textContent).toContain(component.ls.t().poll_edit_closed);
    });
  });
});
