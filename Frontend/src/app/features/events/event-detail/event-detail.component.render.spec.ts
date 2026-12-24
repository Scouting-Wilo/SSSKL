import { TestBed, ComponentFixture } from '@angular/core/testing';
import { signal } from '@angular/core';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { of, throwError } from 'rxjs';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { vi } from 'vitest';
import EventDetailComponent from './event-detail.component';
import { EventService } from '../services/event.service';
import { AuthService } from '../../../core/auth/auth.service';
import { GoogleMapsService } from '../../../core/services/google-maps.service';
import { ThemeService } from '../../../core/services/theme.service';
import { UrlService } from '../../../core/services/url.service';
import { ReactionService } from '../../../core/services/reaction.service';
import { UserProfileDrawerService } from '../../../core/services/user-profile-drawer.service';
import { EventDto } from '../../../core/models/event.model';

describe('EventDetailComponent (rendered)', () => {
  let fixture: ComponentFixture<EventDetailComponent>;
  let component: EventDetailComponent;
  let currentUser: ReturnType<typeof signal<any>>;
  let drawer: { open: ReturnType<typeof vi.fn> };
  let eventService: any;

  const user = (id: string, pic: string | null = null) => ({ userId: id, userName: `user-${id}`, profilePictureUrl: pic });

  const evt = (overrides: Partial<EventDto> = {}) =>
    ({
      id: 'e1',
      title: 'Kamp',
      description: '<p>Leuk <b>kamp</b></p>',
      imageUrl: '/img/e1',
      startDateTime: '2026-07-01T10:00:00Z',
      endDateTime: '2026-07-02T10:00:00Z',
      creatorId: 'creator',
      creatorName: 'Creator',
      creatorProfilePictureUrl: null,
      createdOn: '2026-01-01T00:00:00Z',
      acceptedUsers: [user('a1', '/pic/a1'), user('a2'), user('a3'), user('a4'), user('a5'), user('a6')],
      declinedUsers: [user('d1')],
      requiredRoles: ['Leiding'],
      latitude: 52.1,
      longitude: 5.1,
      locationName: 'Clubhuis',
      userResponse: 'Accepted',
      ...overrides,
    }) as unknown as EventDto;

  function create(event: EventDto) {
    eventService = {
      getEvent: vi.fn(() => of(event)),
      updateEventImage: vi.fn(() => of(void 0)),
      rsvp: vi.fn(() => of(void 0)),
      answer: vi.fn(() => of(null)),
      getBringList: vi.fn(() => of({ items: [], canManage: false })),
      getPhotos: vi.fn(() => of({ items: [], canUpload: true, maxPhotos: 100 })),
      deleteEvent: vi.fn(() => of(void 0)),
      calendarPath: (id: string) => `/api/v1/Events/${id}/calendar`,
    };
    TestBed.configureTestingModule({
      imports: [EventDetailComponent, NoopAnimationsModule],
      providers: [
        provideRouter([]),
        ConfirmationService,
        { provide: EventService, useValue: eventService },
        { provide: AuthService, useValue: { currentUser, isAuthenticated: () => !!currentUser() } },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: { get: () => 'e1' } } } },
        { provide: GoogleMapsService, useValue: { load: () => of(false), getMapId: () => of(undefined) } },
        { provide: ThemeService, useValue: { isDark: () => false } },
        { provide: UrlService, useValue: { resolveApiUrl: (u: string | null | undefined) => (u ? `https://api${u}` : undefined) } },
        { provide: ReactionService, useValue: { getReactions: vi.fn(() => of([])), toggleReaction: vi.fn(() => of(void 0)) } },
        { provide: UserProfileDrawerService, useValue: drawer },
        { provide: MessageService, useValue: { add: vi.fn() } },
      ],
    });
    fixture = TestBed.createComponent(EventDetailComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  }

  const text = () => (fixture.nativeElement as HTMLElement).textContent ?? '';
  const actions = () => component.actionItems().map((i) => i.label).filter(Boolean);

  beforeEach(() => {
    currentUser = signal<any>({ id: 'creator', roles: ['Leiding'] });
    drawer = { open: vi.fn() };
  });

  it('renders the full event for its creator', () => {
    create(evt());
    const el = fixture.nativeElement as HTMLElement;

    expect(el.querySelector('h1')?.textContent).toContain('Kamp');
    expect(text()).toContain('Clubhuis');
    expect(text()).toContain('Ga naar Google Maps');
    expect(text()).toContain('Toegestane Rollen');
    expect(text()).toContain('+1');
    expect(text()).toContain('user-d1');
    expect(actions()).toEqual(['Delen', 'Agenda', 'Bewerken', 'Afbeelding wijzigen', 'Verwijderen']);
    expect(el.querySelector('p-button[icon="pi pi-ellipsis-v"]')).toBeTruthy();
    expect(el.querySelector('a[href*="google.com/maps"]')?.getAttribute('href')).toContain('52.1,5.1');
    expect(el.querySelector('.rich-text-content')?.innerHTML).toContain('kamp');
  });

  it('links directions to the coordinates, or to the location name without them', () => {
    create(evt());
    const route = () =>
      Array.from((fixture.nativeElement as HTMLElement).querySelectorAll<HTMLAnchorElement>('a')).find((a) =>
        a.textContent?.includes('Route plannen'),
      );
    expect(route()?.getAttribute('href')).toBe('https://www.google.com/maps/dir/?api=1&destination=52.1%2C5.1');

    component.event.set(evt({ latitude: undefined, longitude: undefined, locationName: 'Clubhuis Wilo' } as Partial<EventDto>));
    fixture.detectChanges();
    expect(route()?.getAttribute('href')).toBe('https://www.google.com/maps/dir/?api=1&destination=Clubhuis%20Wilo');

    component.event.set(evt({ locationName: undefined } as Partial<EventDto>));
    fixture.detectChanges();
    expect(route()).toBeUndefined();
  });

  it('opens the profile drawer from attendee avatars and names', () => {
    create(evt());
    const el = fixture.nativeElement as HTMLElement;

    el.querySelectorAll<HTMLElement>('p-avatar').forEach((a) => a.click());
    el.querySelectorAll<HTMLElement>('span.cursor-pointer').forEach((s) => s.click());

    expect(drawer.open).toHaveBeenCalledWith('a1');
    expect(drawer.open).toHaveBeenCalledWith('d1');
    expect(drawer.open).toHaveBeenCalledWith('creator');
  });

  it('lists every organiser and hides delete from co-organisers', () => {
    currentUser.set({ id: 'co', roles: ['Leiding'] });
    create(evt({ organisers: [user('creator'), user('co', '/pic/co')] }));
    const el = fixture.nativeElement as HTMLElement;

    expect(text()).toContain('Organisatoren');
    expect(text()).toContain('user-creator');
    expect(text()).toContain('user-co');
    expect(actions()).toContain('Afbeelding wijzigen');
    expect(actions()).not.toContain('Verwijderen');

    const names = Array.from(el.querySelectorAll<HTMLButtonElement>('li button'));
    names.find((b) => b.textContent?.includes('user-co'))?.click();
    expect(drawer.open).toHaveBeenCalledWith('co');
  });

  it('renders an empty event without location, roles or attendees', () => {
    create(
      evt({
        imageUrl: undefined,
        locationName: undefined,
        latitude: undefined,
        longitude: undefined,
        requiredRoles: [],
        acceptedUsers: [],
        declinedUsers: [],
        creatorProfilePictureUrl: '/pic/c',
        userResponse: 'Declined',
      } as Partial<EventDto>),
    );

    expect(text()).toContain('Nog geen aanmeldingen');
    expect(text()).toContain('Nog geen afmeldingen');
    expect(text()).not.toContain('Toegestane Rollen');
  });

  it('tells users without the right role that they cannot RSVP', () => {
    currentUser.set({ id: 'u2', roles: ['User'] });
    create(evt());

    expect(text()).toContain('Je hebt niet de juiste rol');
    expect(actions()).toEqual(['Delen', 'Agenda']);
  });

  it('shows a login button to anonymous visitors', () => {
    currentUser.set(null);
    create(evt());

    expect(text()).not.toContain('Je hebt niet de juiste rol');
    expect((fixture.nativeElement as HTMLElement).querySelector('p-button[icon="pi pi-sign-in"]')).toBeTruthy();
  });

  it('renders the image dialog with a preview and the selected file', () => {
    create(evt());
    component.imageDialogVisible.set(true);
    component.imagePreview.set('data:image/png;base64,AAAA');
    component.selectedImageFile.set(new File(['x'], 'banner.png', { type: 'image/png' }));
    fixture.detectChanges();

    expect(document.body.textContent).toContain('banner.png');
    expect(document.querySelector('img[alt="Preview van eventafbeelding"]')).toBeTruthy();

    component.imagePreview.set(null);
    fixture.detectChanges();
    expect(document.querySelector('img[alt="Huidige eventafbeelding"]')).toBeTruthy();
  });

  it('renders the image dialog placeholder without any image', () => {
    create(evt({ imageUrl: undefined } as Partial<EventDto>));
    component.imageDialogVisible.set(true);
    fixture.detectChanges();

    expect(document.body.textContent).toContain('Geen afbeelding beschikbaar');
  });

  it('downloads the calendar file from the menu', () => {
    create(evt());
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      expect(this.getAttribute('href')).toBe('https://api/api/v1/Events/e1/calendar');
      expect(this.hasAttribute('download')).toBe(true);
    });

    component.actionItems().find((i) => i.label === 'Agenda')?.command?.({});

    expect(click).toHaveBeenCalledTimes(1);
    click.mockRestore();
  });

  it('runs share, image and delete from the menu', () => {
    create(evt());
    const share = vi.spyOn(component, 'share').mockImplementation(() => undefined);
    const image = vi.spyOn(component, 'triggerImageUpload').mockImplementation(() => undefined);
    const del = vi.spyOn(component, 'deleteEvent').mockImplementation(() => undefined);
    const run = (label: string) => component.actionItems().find((i) => i.label === label)?.command?.({});

    run('Delen');
    run('Afbeelding wijzigen');
    run('Verwijderen');

    expect(share).toHaveBeenCalled();
    expect(image).toHaveBeenCalled();
    expect(del).toHaveBeenCalled();
    expect(component.actionItems().find((i) => i.label === 'Bewerken')?.routerLink).toEqual(['/events', 'e1', 'edit']);
  });

  it('shows the capacity and deadline, and disables accepting when full', () => {
    currentUser.set({ id: 'u2', roles: ['Leiding'] });
    create(evt({ userResponse: null, maxAttendees: 6, isFull: true, responseDeadline: '2030-01-01T12:00:00Z', responsesClosed: false } as Partial<EventDto>));
    const el = fixture.nativeElement as HTMLElement;

    expect(text()).toContain('6 van 6 plekken bezet');
    expect(text()).toContain('Vol');
    expect(text()).toContain('Aanmelden kan tot');
    expect(component.canAccept()).toBe(false);
    expect(el.querySelector('p-button[icon="pi pi-check"] button')?.hasAttribute('disabled')).toBe(true);
    expect(el.querySelector('p-button[icon="pi pi-times"] button')?.hasAttribute('disabled')).toBe(false);
  });

  it('keeps accepting possible for someone who already accepted a full event', () => {
    create(evt({ maxAttendees: 6, isFull: true } as Partial<EventDto>));

    expect(component.canAccept()).toBe(true);
  });

  it('closes responses after the deadline', () => {
    create(evt({ responseDeadline: '2020-01-01T12:00:00Z', responsesClosed: true } as Partial<EventDto>));
    const el = fixture.nativeElement as HTMLElement;

    expect(text()).toContain('Aanmelden is gesloten');
    expect(component.canAccept()).toBe(false);
    expect(el.querySelector('p-button[icon="pi pi-times"] button')?.hasAttribute('disabled')).toBe(true);
  });

  it('reloads and warns when the RSVP is refused with 409', () => {
    create(evt());
    const messages = TestBed.inject(MessageService) as unknown as { add: ReturnType<typeof vi.fn> };
    eventService.answer.mockReturnValue(throwError(() => ({ status: 409 })));
    eventService.getEvent.mockClear();

    component.answer('yes');

    expect(eventService.getEvent).toHaveBeenCalledWith('e1');
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'warn' }));
  });

  it('answers with the buttons, shows notes and saves a changed note', () => {
    const future = {
      startDateTime: '2099-07-01T10:00:00Z',
      endDateTime: '2099-07-02T10:00:00Z',
      requiredRoles: [],
      userResponse: null,
      userAnswer: 'maybe',
      userNote: 'Later',
      acceptedUsers: [{ ...user('a1'), note: 'Neem taart mee' }],
      maybeUsers: [{ ...user('creator', '/pic/c'), note: 'Later' }, user('m2')],
      declinedUsers: [{ ...user('d1'), note: 'Ziek' }],
    };
    create(evt(future as Partial<EventDto>));
    const el = fixture.nativeElement as HTMLElement;
    const button = (label: string) =>
      [...el.querySelectorAll('.answer-buttons button')].find((b) => b.textContent?.includes(label)) as HTMLButtonElement;
    eventService.answer.mockReturnValue(of(evt({ ...future, userAnswer: 'yes', userNote: 'Later' } as Partial<EventDto>)));

    expect(text()).toContain('Neem taart mee');
    expect(text()).toContain('Ziek');
    expect(text()).toContain('user-m2');
    expect(el.querySelector('p-button[icon="pi pi-save"]')).toBeNull();

    button('Misschien').click();
    button('Afwezig').click();
    button('Aanwezig').click();
    fixture.detectChanges();
    expect(eventService.answer.mock.calls.map((c: unknown[]) => c[1])).toEqual(['maybe', 'no', 'yes']);

    const input = el.querySelector('#answer-note') as HTMLInputElement;
    input.value = 'Iets later';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    (el.querySelector('p-button[icon="pi pi-save"] button') as HTMLButtonElement).click();
    expect(eventService.answer).toHaveBeenLastCalledWith('e1', 'yes', 'Iets later');
  });

  it('says nobody is in doubt yet', () => {
    create(evt({ startDateTime: '2099-07-01T10:00:00Z', endDateTime: '2099-07-02T10:00:00Z', requiredRoles: [] } as Partial<EventDto>));
    expect(text()).toContain('Nog niemand twijfelt');
  });

  it('shows a spinner while loading', () => {
    create(evt());
    component.loading.set(true);
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelector('p-progress-spinner')).toBeTruthy();
  });
});
