import { registerLocaleData } from '@angular/common';
import localeNl from '@angular/common/locales/nl';
import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { ActivatedRoute, provideRouter } from '@angular/router';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { of } from 'rxjs';
import { MessageService } from '@openng/optimus-ui/api';
import { vi } from 'vitest';
import EventEditComponent from './event-edit.component';
import { EventService } from '../services/event.service';
import { EventPollService } from '../services/event-poll.service';
import { AuthService } from '../../../core/auth/auth.service';
import { RoleService } from '../../admin/services/role.service';
import { EmbeddedService } from '../../../core/services/embedded.service';
import { ApplicationUserService } from '../../users/services/application-user.service';
import { GoogleMapsService } from '../../../core/services/google-maps.service';
import { ThemeService } from '../../../core/services/theme.service';
import { UrlService } from '../../../core/services/url.service';

registerLocaleData(localeNl, 'nl-NL');

/** Renders the real template (the logic spec replaces it with an empty one). */
describe('EventEditComponent (render)', () => {
  const evt = {
    id: 'e1',
    title: 'Kamp',
    description: 'Leuk',
    imageUrl: '/img/e1',
    startDateTime: '2026-07-01T10:00:00Z',
    endDateTime: '2026-07-01T12:00:00Z',
    creatorName: 'Jan',
    creatorId: 'jan-id',
    organisers: [
      { userId: 'jan-id', userName: 'Jan' },
      { userId: 'kees-id', userName: 'Kees' },
    ],
    requiredRoles: [],
  };

  function create(id: string | null) {
    return createFixture(id).nativeElement as HTMLElement;
  }

  function createFixture(id: string | null) {
    TestBed.configureTestingModule({
      imports: [EventEditComponent, NoopAnimationsModule],
      providers: [
        provideRouter([]),
        { provide: EmbeddedService, useValue: { isEmbedded: false } },
        { provide: EventService, useValue: { getEvent: vi.fn(() => of(evt)) } },
        { provide: RoleService, useValue: { getAllRoles: vi.fn(() => of([{ name: 'Leiding' }])) } },
        {
          provide: ApplicationUserService,
          useValue: {
            getUsers: vi.fn(() =>
              of({
                items: [
                  { id: 'jan-id', fullName: 'Jan', userName: 'jan' },
                  { id: 'kees-id', fullName: 'Kees', userName: 'kees' },
                ],
                totalCount: 2,
              }),
            ),
          },
        },
        { provide: AuthService, useValue: { currentUser: signal({ id: 'jan-id', userName: 'jan', roles: [] }) } },
        { provide: MessageService, useValue: { add: vi.fn() } },
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: { get: () => id }, queryParamMap: { get: () => null } } } },
        { provide: EventPollService, useValue: { getPoll: vi.fn() } },
        { provide: GoogleMapsService, useValue: { load: () => of(false), getMapId: () => of(undefined) } },
        { provide: ThemeService, useValue: { isDark: () => false } },
        { provide: UrlService, useValue: { resolveApiUrl: (u: string | null | undefined) => (u ? `https://api${u}` : undefined) } },
      ],
    });
    const fixture = TestBed.createComponent(EventEditComponent);
    fixture.detectChanges();
    return fixture;
  }

  it('renders the edit form with the organisers field and hint', () => {
    const el = create('e1');

    expect(el.querySelector('h1')?.textContent).toContain('Evenement Bewerken');
    expect(el.textContent).toContain('Organisatoren');
    expect(el.textContent).toContain('Alleen de maker en beheerders kunnen het verwijderen');
    expect(el.querySelector('#organiserIds')).not.toBeNull();
    expect(el.textContent).toContain('Kees');
    expect(el.querySelector('img')?.getAttribute('src')).toBe('https://api/img/e1');
  });

  it('renders an empty form for a new event', () => {
    const el = create(null);

    expect(el.querySelector('h1')?.textContent).toContain('Evenement Toevoegen');
    expect(el.querySelector('img')).toBeNull();
  });

  it('shows the repeat end date with its limits, the required message and the preview', () => {
    const fixture = createFixture(null);
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('#repeatUntil')).toBeNull();

    const form = fixture.componentInstance.eventForm;
    form.patchValue({ startDateTime: new Date(2027, 0, 5, 19, 0), repeat: 'weekly' });
    form.get('repeatUntil')!.markAsTouched();
    fixture.detectChanges();

    expect(el.querySelector('#repeatUntil')).not.toBeNull();
    expect(fixture.componentInstance.repeatMinDate()).toEqual(new Date(2027, 0, 6));
    expect(fixture.componentInstance.repeatMaxDate()).toEqual(new Date(2028, 0, 5));
    expect(el.textContent).toContain('Kies tot wanneer');

    form.patchValue({ repeatUntil: new Date(2027, 0, 26) });
    fixture.detectChanges();
    expect(el.textContent).toContain('4');
  });
});
