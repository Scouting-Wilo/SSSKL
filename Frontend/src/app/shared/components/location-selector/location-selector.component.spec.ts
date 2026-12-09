import { TestBed, ComponentFixture } from '@angular/core/testing';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { of, throwError } from 'rxjs';
import { vi, describe, it, expect, beforeEach } from 'vitest';
import { LocationSelectorComponent, LocationResult, sanitizeCoordinate } from './location-selector.component';
import { GoogleMapsService } from '../../../core/services/google-maps.service';
import { ThemeService } from '../../../core/services/theme.service';
import { EventService, PlaceDto } from '../../../features/events/services/event.service';

describe('LocationSelectorComponent', () => {
  let fixture: ComponentFixture<LocationSelectorComponent>;
  let component: LocationSelectorComponent;
  let searchPlaces: ReturnType<typeof vi.fn>;
  let emitted: (LocationResult | null)[];

  const place: PlaceDto = { name: 'Clubhuis', address: 'Hoofdstraat 1, Utrecht', latitude: 52.09, longitude: 5.12 };

  async function create(inputs: Record<string, unknown> = {}) {
    await TestBed.configureTestingModule({
      imports: [LocationSelectorComponent, NoopAnimationsModule],
      providers: [
        { provide: EventService, useValue: { searchPlaces } },
        // No Google Maps script: the search still works, without a map.
        { provide: GoogleMapsService, useValue: { load: () => of(false), getMapId: () => of(undefined) } },
        { provide: ThemeService, useValue: { isDark: () => false } },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(LocationSelectorComponent);
    component = fixture.componentInstance;
    for (const [k, v] of Object.entries(inputs)) fixture.componentRef.setInput(k, v);
    emitted = [];
    component.locationChanged.subscribe((v) => emitted.push(v));
    fixture.detectChanges();
  }

  const el = () => fixture.nativeElement as HTMLElement;
  const buttons = () => Array.from(el().querySelectorAll<HTMLButtonElement>('button'));

  beforeEach(() => {
    searchPlaces = vi.fn(() => of([place]));
  });

  it('shows the search box without a location', async () => {
    await create();

    expect(el().querySelector('#locationSearch')).toBeTruthy();
    expect(component.hasLocation()).toBe(false);
    expect(el().textContent).toContain('Kies een plek uit de lijst');
  });

  it('searches through the API and picks a place', async () => {
    await create();

    component.search({ query: ' club ', originalEvent: new Event('input') });
    expect(searchPlaces).toHaveBeenCalledWith('club');
    expect(component.suggestions()).toEqual([place]);

    component.select({ value: place, originalEvent: new Event('click') });
    fixture.detectChanges();
    await fixture.whenStable();

    expect(emitted).toEqual([{ name: 'Clubhuis', lat: 52.09, lng: 5.12 }]);
    expect(component.hasLocation()).toBe(true);
    expect(component.suggestions()).toEqual([]);
    expect(el().textContent).toContain('Hoofdstraat 1, Utrecht');
    expect((el().querySelector('#locationName') as HTMLInputElement).value).toBe('Clubhuis');
    expect(component.showsMap()).toBe(false);
  });

  it('finds nothing when the search fails', async () => {
    searchPlaces = vi.fn(() => throwError(() => new Error('offline')));
    await create();

    component.search({ query: 'club', originalEvent: new Event('input') });

    expect(component.suggestions()).toEqual([]);
  });

  it('uses typed text as a name without coordinates', async () => {
    await create();

    component.onQueryChange('  Bij Anna thuis ');
    fixture.detectChanges();
    buttons().find((b) => b.textContent?.includes('Bij Anna thuis'))!.click();
    fixture.detectChanges();

    expect(emitted).toEqual([{ name: 'Bij Anna thuis', lat: null, lng: null }]);
    expect(component.hasLocation()).toBe(true);
  });

  it('offers no typed name for an empty box or a picked place', async () => {
    await create();

    component.onQueryChange('  ');
    expect(component.typedText()).toBe('');
    component.onQueryChange(place);
    expect(component.typedText()).toBe('');
    component.useTyped();
    expect(emitted).toEqual([]);
  });

  it('renames and clears the location', async () => {
    await create({ initialName: 'Clubhuis', initialLatitude: 52.09, initialLongitude: 5.12 });

    component.rename('Ons clubhuis');
    expect(emitted).toEqual([{ name: 'Ons clubhuis', lat: 52.09, lng: 5.12 }]);

    buttons().find((b) => b.textContent?.includes('Andere locatie'))!.click();
    fixture.detectChanges();

    expect(emitted.at(-1)).toBeNull();
    expect(el().querySelector('#locationSearch')).toBeTruthy();
  });

  it('takes the loaded event once, repairing mangled coordinates', async () => {
    await create();

    fixture.componentRef.setInput('initialName', 'Bos');
    fixture.componentRef.setInput('initialLatitude', 521234);
    fixture.componentRef.setInput('initialLongitude', 5.1);
    fixture.detectChanges();
    expect(component.name()).toBe('Bos');
    expect(component.lat()).toBeCloseTo(52.1234);

    fixture.componentRef.setInput('initialName', 'Iets anders');
    fixture.detectChanges();
    expect(component.name()).toBe('Bos');
  });

  it('keeps a name-only location without coordinates', async () => {
    await create({ initialName: 'Bos', initialLatitude: 52, initialLongitude: null });

    expect(component.name()).toBe('Bos');
    expect(component.lat()).toBeNull();
  });

  it('sanitizes coordinates', () => {
    expect(sanitizeCoordinate(undefined)).toBeNull();
    expect(sanitizeCoordinate(Number.NaN)).toBeNull();
    expect(sanitizeCoordinate(0)).toBe(0);
    expect(sanitizeCoordinate(-4.5)).toBe(-4.5);
    expect(sanitizeCoordinate(51234)).toBeCloseTo(51.234);
  });
});
