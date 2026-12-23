import { registerLocaleData } from '@angular/common';
import localeNl from '@angular/common/locales/nl';
import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { of, throwError } from 'rxjs';
import { MessageService } from '@openng/optimus-ui/api';
import { vi } from 'vitest';
import EventEditComponent from './event-edit.component';
import { EventService } from '../services/event.service';
import { EventPollService } from '../services/event-poll.service';
import { AuthService } from '../../../core/auth/auth.service';
import { RoleService } from '../../admin/services/role.service';
import { EmbeddedService } from '../../../core/services/embedded.service';
import { ApplicationUserService } from '../../users/services/application-user.service';

registerLocaleData(localeNl, 'nl-NL');

describe('EventEditComponent', () => {
  let component: EventEditComponent;
  let eventService: any;
  let roleService: { getAllRoles: ReturnType<typeof vi.fn> };
  let userService: { getUsers: ReturnType<typeof vi.fn> };
  let messageService: { add: ReturnType<typeof vi.fn> };
  let pollService: { getPoll: ReturnType<typeof vi.fn> };
  let router: { navigate: ReturnType<typeof vi.fn> };
  let currentUser: ReturnType<typeof signal<any>>;

  const evt = {
    id: 'e1',
    title: 'Kamp',
    description: 'Leuk',
    imageUrl: '/img/e1',
    startDateTime: '2026-07-01T10:00:00Z',
    endDateTime: '2026-07-01T12:00:00Z',
    creatorName: 'jan',
    creatorId: 'jan-id',
    organisers: [
      { userId: 'jan-id', userName: 'Jan' },
      { userId: 'kees-id', userName: 'Kees' },
    ],
    locationName: 'Clubhuis',
    latitude: 52.1,
    longitude: 5.1,
    requiredRoles: ['Leiding'],
  };

  function create(id: string | null = null, embedded = false, pollId: string | null = null) {
    TestBed.configureTestingModule({
      imports: [EventEditComponent],
      providers: [
        { provide: EmbeddedService, useValue: { isEmbedded: embedded, notifyNative: vi.fn() } },
        { provide: EventService, useValue: eventService },
        { provide: RoleService, useValue: roleService },
        { provide: ApplicationUserService, useValue: userService },
        { provide: AuthService, useValue: { currentUser } },
        { provide: Router, useValue: router },
        { provide: MessageService, useValue: messageService },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: { get: () => id }, queryParamMap: { get: () => pollId } } } },
        { provide: EventPollService, useValue: pollService },
      ],
    });
    TestBed.overrideComponent(EventEditComponent, { set: { template: '' } });
    const fixture = TestBed.createComponent(EventEditComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  }

  beforeEach(() => {
    eventService = {
      getEvent: vi.fn(() => of(evt)),
      createEvent: vi.fn(() => of({})),
      updateEvent: vi.fn(() => of({})),
    };
    roleService = { getAllRoles: vi.fn(() => of([{ name: 'Leiding' }])) };
    userService = {
      getUsers: vi.fn(() =>
        of({
          items: [
            { id: 'kees-id', fullName: 'Kees', userName: 'kees' },
            { id: 'jan-id', fullName: 'Jan', userName: 'jan' },
            { id: 'anna-id', fullName: 'Anna', userName: 'anna' },
          ],
          totalCount: 3,
        }),
      ),
    };
    messageService = { add: vi.fn() };
    pollService = {
      getPoll: vi.fn(() =>
        of({
          id: 'p1',
          title: 'Kerstdiner',
          description: 'Wie kookt?\n<lekker>',
          requiredRoles: ['Leiding'],
          chosenOptionId: 'o2',
          options: [
            { id: 'o1', startDateTime: '2026-12-18T18:00:00Z', endDateTime: null },
            { id: 'o2', startDateTime: '2026-12-19T18:00:00Z', endDateTime: null },
          ],
        }),
      ),
    };
    router = { navigate: vi.fn() };
    currentUser = signal<any>({ id: 'jan-id', userName: 'jan', roles: [] });
  });

  afterEach(() => vi.useRealTimers());

  it('starts empty for a new event and loads the roles', () => {
    create();
    expect(component.isEdit).toBe(false);
    expect(eventService.getEvent).not.toHaveBeenCalled();
    expect(component.availableRoles()).toEqual([{ name: 'Leiding' }]);
  });

  it('logs when the roles cannot be loaded', () => {
    const error = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    roleService.getAllRoles.mockReturnValue(throwError(() => new Error('x')));
    create();
    expect(error).toHaveBeenCalledWith('Failed to load roles');
  });

  it('loads an event the creator may edit', () => {
    create('e1');
    expect(component.isEdit).toBe(true);
    expect(component.eventId).toBe('e1');
    expect(component.currentImageUri()).toBe('/img/e1');
    expect(component.eventForm.value.title).toBe('Kamp');
    expect(component.eventForm.value.requiredRoles).toEqual(['Leiding']);
  });

  it('offers every user but the creator as organiser, sorted by name', () => {
    create('e1');
    expect(component.organiserOptions().map((u) => u.id)).toEqual(['anna-id', 'kees-id']);
    expect(component.eventForm.value.organiserIds).toEqual(['kees-id']);
  });

  it('lets a co-organiser edit the event', () => {
    currentUser.set({ id: 'kees-id', userName: 'kees', roles: [] });
    create('e1');
    expect(messageService.add).not.toHaveBeenCalled();
    expect(component.eventForm.value.title).toBe('Kamp');
  });

  it('always sends the creator with the organisers, so clearing co-organisers reaches the API', () => {
    create('e1');
    component.eventForm.patchValue({ organiserIds: [] });
    component.onSubmit();

    const formData: FormData = eventService.updateEvent.mock.calls[0][1];
    expect(formData.getAll('OrganiserIds[0]')).toEqual(['jan-id']);
    expect(formData.get('OrganiserIds[1]')).toBeNull();
  });

  it('sends the response deadline and attendee limit, and leaves them out when empty', () => {
    create('e1');
    component.eventForm.patchValue({ responseDeadline: new Date('2026-06-30T18:00:00Z'), maxAttendees: 20 });
    component.onSubmit();

    let formData: FormData = eventService.updateEvent.mock.calls[0][1];
    expect(formData.get('ResponseDeadline')).toBe('2026-06-30T18:00:00.000Z');
    expect(formData.get('MaxAttendees')).toBe('20');

    component.eventForm.patchValue({ responseDeadline: null, maxAttendees: null });
    component.onSubmit();

    formData = eventService.updateEvent.mock.calls[1][1];
    expect(formData.get('ResponseDeadline')).toBeNull();
    expect(formData.get('MaxAttendees')).toBeNull();
  });

  it('logs when the users cannot be loaded', () => {
    const error = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    userService.getUsers.mockReturnValue(throwError(() => new Error('x')));
    create();
    expect(error).toHaveBeenCalledWith('Failed to load users');
  });

  it('sends other users back to the events list', () => {
    vi.useFakeTimers();
    currentUser.set({ id: 'piet-id', userName: 'piet', roles: [] });
    create('e1');
    expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({ summary: 'Toegang geweigerd' }));
    vi.advanceTimersByTime(1500);
    expect(router.navigate).toHaveBeenCalledWith(['/events']);
  });

  it('lets admins edit any event and reports load failures', () => {
    currentUser.set({ id: 'admin-id', userName: 'admin', roles: ['Admin'] });
    create('e1');
    expect(component.eventForm.value.title).toBe('Kamp');

    eventService.getEvent.mockReturnValue(throwError(() => new Error('x')));
    component.loadEvent('e1');
    expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({ detail: 'Kan evenement niet laden' }));
  });

  it('defaults the end time to one hour after the start', () => {
    create();
    const start = new Date('2026-07-01T10:00:00Z');
    component.eventForm.patchValue({ startDateTime: start });
    expect(component.eventForm.value.endDateTime).toEqual(new Date('2026-07-01T11:00:00Z'));

    component.eventForm.patchValue({ endDateTime: '2026-07-01T09:00:00Z' });
    component.eventForm.patchValue({ startDateTime: '2026-07-01T10:00:00Z' });
    expect(component.eventForm.value.endDateTime).toEqual(new Date('2026-07-01T11:00:00Z'));

    component.eventForm.patchValue({ endDateTime: new Date('2026-07-01T15:00:00Z') });
    component.eventForm.patchValue({ startDateTime: start });
    expect(component.eventForm.value.endDateTime).toEqual(new Date('2026-07-01T15:00:00Z'));

    component.eventForm.patchValue({ startDateTime: 'not a date' });
    component.eventForm.patchValue({ startDateTime: null });
    expect(component.eventForm.value.endDateTime).toEqual(new Date('2026-07-01T15:00:00Z'));
  });

  it('sets and clears the location', () => {
    create();
    expect(component.hasUnsavedChanges()).toBe(false);
    component.onLocationChanged({ name: 'Bos', lat: 51, lng: 4 });
    expect(component.hasUnsavedChanges()).toBe(true);
    expect(component.eventForm.value).toEqual(expect.objectContaining({ locationName: 'Bos', latitude: 51, longitude: 4 }));

    component.onLocationChanged(null);
    expect(component.eventForm.value).toEqual(expect.objectContaining({ locationName: null, latitude: null }));
  });

  it('creates a new event as form data', () => {
    vi.useFakeTimers();
    create();
    component.onSubmit();
    expect(eventService.createEvent).not.toHaveBeenCalled();

    component.eventForm.patchValue({
      title: 'Kamp',
      description: 'Leuk',
      startDateTime: new Date('2026-07-01T10:00:00Z'),
      endDateTime: '2026-07-01T12:00:00Z',
      locationName: 'Bos',
      latitude: 51,
      longitude: 4,
      requiredRoles: ['Leiding', 'Bestuur'],
      organiserIds: ['kees-id'],
    });
    component.eventForm.markAsDirty();
    component.onSubmit();
    expect(component.hasUnsavedChanges()).toBe(false);

    const formData: FormData = eventService.createEvent.mock.calls[0][0];
    expect(formData.get('Title')).toBe('Kamp');
    expect(formData.get('StartDateTime')).toBe('2026-07-01T10:00:00.000Z');
    expect(formData.get('EndDateTime')).toBe('2026-07-01T12:00:00.000Z');
    expect(formData.get('Latitude')).toBe('51');
    expect(formData.get('RequiredRoles[1]')).toBe('Bestuur');
    expect(formData.get('OrganiserIds[0]')).toBe('jan-id');
    expect(formData.get('OrganiserIds[1]')).toBe('kees-id');
    expect(component.submitting()).toBe(false);

    vi.advanceTimersByTime(1000);
    expect(router.navigate).toHaveBeenCalledWith(['/events']);
  });

  it('sends a weekly repeat with its last day, previews it and reports how many were made', () => {
    eventService.createEvent = vi.fn(() => of({ id: 'e9', createdCount: 4 }));
    create();
    component.eventForm.patchValue({
      title: 'Opkomst',
      description: 'Elke dinsdag',
      startDateTime: new Date(2027, 0, 5, 20, 0),
      endDateTime: new Date(2027, 0, 5, 22, 0),
      repeat: 'weekly',
    });
    expect(component.eventForm.valid).toBe(false);

    component.eventForm.patchValue({ repeatUntil: new Date(2027, 0, 26) });
    expect(component.repeatPreview()).toBe('Maakt 4 losse evenementen, de laatste op di 26 jan 2027.');
    component.onSubmit();

    const formData: FormData = eventService.createEvent.mock.calls[0][0];
    expect(formData.get('Repeat')).toBe('weekly');
    expect(formData.get('RepeatUntil')).toBe('2027-01-26');
    expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({ detail: '4 evenementen aangemaakt' }));
  });

  it('sends no repeat by default', () => {
    create();
    component.eventForm.patchValue({
      title: 'Kamp',
      description: 'Leuk',
      startDateTime: new Date(2027, 0, 5, 20, 0),
      endDateTime: new Date(2027, 0, 5, 22, 0),
    });
    expect(component.repeatPreview()).toBeNull();
    component.onSubmit();

    const formData: FormData = eventService.createEvent.mock.calls[0][0];
    expect(formData.get('Repeat')).toBeNull();
    expect(formData.get('RepeatUntil')).toBeNull();
  });

  it('updates an existing event and reports failures', () => {
    create('e1');
    eventService.updateEvent.mockReturnValue(throwError(() => new Error('x')));
    component.onSubmit();

    expect(eventService.updateEvent).toHaveBeenCalledWith('e1', expect.any(FormData));
    expect(component.submitting()).toBe(false);
    expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({ detail: 'Opslaan mislukt' }));
  });

  describe('in the mobile app', () => {
    function fill() {
      component.eventForm.patchValue({
        title: 'Kamp',
        description: 'Leuk',
        startDateTime: new Date('2026-07-01T10:00:00Z'),
        endDateTime: new Date('2026-07-01T12:00:00Z'),
      });
    }

    it('goes to the new event after creating it, so the app shows it natively', () => {
      vi.useFakeTimers();
      eventService.createEvent.mockReturnValue(of({ id: 'new1' }));
      create(null, true);
      fill();

      component.onSubmit();
      vi.advanceTimersByTime(1000);

      expect(router.navigate).toHaveBeenCalledWith(['/events', 'new1']);
    });

    it('goes back to the edited event', () => {
      vi.useFakeTimers();
      currentUser.set({ id: 'jan-id', userName: 'jan', roles: ['Admin'] });
      create('e1', true);
      fill();

      component.onSubmit();
      vi.advanceTimersByTime(1000);

      expect(router.navigate).toHaveBeenCalledWith(['/events', 'e1']);
    });
  });

  describe('from a date poll', () => {
    it('fills in the poll and its chosen date, an hour long without an end', () => {
      create(null, false, 'p1');
      expect(pollService.getPoll).toHaveBeenCalledWith('p1');
      const value = component.eventForm.value;
      expect(value.title).toBe('Kerstdiner');
      expect(value.description).toBe('<p>Wie kookt?</p><p>&lt;lekker&gt;</p>');
      expect(value.requiredRoles).toEqual(['Leiding']);
      expect((value.startDateTime as Date).toISOString()).toBe('2026-12-19T18:00:00.000Z');
      expect((value.endDateTime as Date).toISOString()).toBe('2026-12-19T19:00:00.000Z');
    });

    it('links the new event to the poll', () => {
      create(null, false, 'p1');
      component.onSubmit();
      const formData: FormData = eventService.createEvent.mock.calls[0][0];
      expect(formData.get('PollId')).toBe('p1');
    });

    it('does not link when the poll cannot be loaded', () => {
      pollService.getPoll.mockReturnValue(throwError(() => new Error('x')));
      create(null, false, 'p1');
      expect(component.pollId).toBeNull();
      expect(messageService.add).toHaveBeenCalled();
    });

    it('ignores pollId when editing an event', () => {
      create('e1', false, 'p1');
      expect(pollService.getPoll).not.toHaveBeenCalled();
      expect(component.pollId).toBeNull();
    });
  });
});
