import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router } from '@angular/router';
import { of } from 'rxjs';
import { MessageService } from 'primeng/api';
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

  function create(id: string | null = null) {
    TestBed.configureTestingModule({
      imports: [EventPollEditComponent],
      providers: [
        { provide: EventPollService, useValue: service },
        { provide: RoleService, useValue: { getAllRoles: vi.fn(() => of([{ name: 'Leiding' }])) } },
        { provide: Router, useValue: router },
        { provide: MessageService, useValue: { add: vi.fn() } },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: { get: () => id } } } },
      ],
    });
    TestBed.overrideComponent(EventPollEditComponent, { set: { template: '' } });
    const fixture = TestBed.createComponent(EventPollEditComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  }

  beforeEach(() => {
    service = {
      getPoll: vi.fn(() => of(existing)),
      createPoll: vi.fn(() => of({ id: 'new-id' })),
      updatePoll: vi.fn(() => of({ id: 'p1' })),
    };
    router = { navigate: vi.fn() };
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
});
