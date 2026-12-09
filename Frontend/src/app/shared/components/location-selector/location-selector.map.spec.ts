import { TestBed, ComponentFixture } from '@angular/core/testing';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { of } from 'rxjs';
import { vi, describe, it, expect, beforeEach, afterEach } from 'vitest';
import { LocationSelectorComponent, LocationResult } from './location-selector.component';
import { GoogleMapsService } from '../../../core/services/google-maps.service';
import { ThemeService } from '../../../core/services/theme.service';
import { EventService } from '../../../features/events/services/event.service';

describe('LocationSelectorComponent with the map', () => {
  let fixture: ComponentFixture<LocationSelectorComponent>;
  let component: LocationSelectorComponent;
  let mapListeners: Record<string, (e: any) => void>;
  let markerListeners: Record<string, () => void>;
  let marker: any;
  let map: any;
  let Map: ReturnType<typeof vi.fn>;
  let emitted: (LocationResult | null)[];
  let dark: boolean;

  async function create(inputs: Record<string, unknown>) {
    await TestBed.configureTestingModule({
      imports: [LocationSelectorComponent, NoopAnimationsModule],
      providers: [
        { provide: EventService, useValue: { searchPlaces: () => of([]) } },
        { provide: GoogleMapsService, useValue: { load: () => of(true), getMapId: () => of('map-id') } },
        { provide: ThemeService, useValue: { isDark: () => dark } },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(LocationSelectorComponent);
    component = fixture.componentInstance;
    for (const [k, v] of Object.entries(inputs)) fixture.componentRef.setInput(k, v);
    emitted = [];
    component.locationChanged.subscribe((v) => emitted.push(v));
    fixture.detectChanges();
    await fixture.whenStable();
    await Promise.resolve();
  }

  beforeEach(() => {
    dark = true;
    mapListeners = {};
    markerListeners = {};
    map = {
      addListener: vi.fn((name: string, fn: (e: any) => void) => (mapListeners[name] = fn)),
      setCenter: vi.fn(),
    };
    Map = vi.fn(function () {
      return map;
    });
    (window as any).google = {
      maps: {
        Map,
        ColorScheme: { DARK: 'DARK', LIGHT: 'LIGHT' },
        importLibrary: vi.fn(async () => ({
          AdvancedMarkerElement: vi.fn(function (options: any) {
            marker = {
              ...options,
              addListener: vi.fn((name: string, fn: () => void) => (markerListeners[name] = fn)),
            };
            return marker;
          }),
        })),
      },
    };
  });

  afterEach(() => {
    delete (window as any).google;
  });

  it('shows the place on a dark map with a draggable pin', async () => {
    await create({ initialName: 'Clubhuis', initialLatitude: 52.09, initialLongitude: 5.12 });

    expect(Map).toHaveBeenCalledWith(
      expect.any(HTMLElement),
      expect.objectContaining({ center: { lat: 52.09, lng: 5.12 }, zoom: 16, mapId: 'map-id', colorScheme: 'DARK' }),
    );
    expect(marker.gmpDraggable).toBe(true);
    expect(marker.title).toBe('Clubhuis');
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('sleep de pin');
  });

  it('moves the spot on a click, keeping the name', async () => {
    await create({ initialName: 'Clubhuis', initialLatitude: 52.09, initialLongitude: 5.12 });

    mapListeners['click']({ latLng: { lat: () => 52.1, lng: () => 5.2 } });
    fixture.detectChanges();

    expect(emitted).toEqual([{ name: 'Clubhuis', lat: 52.1, lng: 5.2 }]);
    expect(map.setCenter).toHaveBeenCalledWith({ lat: 52.1, lng: 5.2 });
    expect(marker.position).toEqual({ lat: 52.1, lng: 5.2 });

    mapListeners['click']({});
    expect(emitted).toHaveLength(1);
  });

  it('moves the spot when the pin is dragged', async () => {
    await create({ initialName: 'Clubhuis', initialLatitude: 52.09, initialLongitude: 5.12 });

    marker.position = { lat: () => 52.3, lng: () => 5.3 };
    markerListeners['dragend']();
    expect(emitted.at(-1)).toEqual({ name: 'Clubhuis', lat: 52.3, lng: 5.3 });

    marker.position = { lat: 52.4, lng: 5.4 };
    markerListeners['dragend']();
    expect(emitted.at(-1)).toEqual({ name: 'Clubhuis', lat: 52.4, lng: 5.4 });

    marker.position = null;
    markerListeners['dragend']();
    expect(emitted).toHaveLength(2);
  });

  it('shows no map for a name without coordinates', async () => {
    await create({ initialName: 'Bos' });

    expect(Map).not.toHaveBeenCalled();
    expect(component.showsMap()).toBe(false);
  });

  it('uses the light scheme in light mode', async () => {
    dark = false;
    await create({ initialName: 'Clubhuis', initialLatitude: 52.09, initialLongitude: 5.12 });

    expect(Map).toHaveBeenCalledWith(expect.any(HTMLElement), expect.objectContaining({ colorScheme: 'LIGHT' }));
  });
});
