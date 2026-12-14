import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { AutoCompleteModule, AutoCompleteCompleteEvent, AutoCompleteSelectEvent } from '@openng/optimus-ui/autocomplete';
import { ButtonModule } from '@openng/optimus-ui/button';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { Subject, catchError, of, switchMap, take } from 'rxjs';
import { GoogleMapsService } from '../../../core/services/google-maps.service';
import { LanguageService } from '../../../core/services/language.service';
import { ThemeService } from '../../../core/services/theme.service';
import { EventService, PlaceDto } from '../../../features/events/services/event.service';

/** The chosen location: a name, with coordinates when it was picked from the search or the map. */
export interface LocationResult {
  name: string;
  lat: number | null;
  lng: number | null;
}

/**
 * The event form's location field. Search a place (the API's place search, Google Places on the server), or use
 * the typed text as a name without a map. A chosen place gets an editable name and, when the Google Maps script
 * loads, a map where a click or a dragged pin fine-tunes the spot.
 */
@Component({
  selector: 'app-location-selector',
  imports: [FormsModule, AutoCompleteModule, ButtonModule, InputTextModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (!hasLocation()) {
      <div class="flex flex-col gap-2">
        <p-autocomplete
          inputId="locationSearch"
          [ngModel]="query()"
          (ngModelChange)="onQueryChange($event)"
          [suggestions]="suggestions()"
          (completeMethod)="search($event)"
          (onSelect)="select($event)"
          [minQueryLength]="3"
          [delay]="400"
          [showEmptyMessage]="true"
          [emptyMessage]="ls.t().location_no_places"
          [placeholder]="ls.t().location_search_placeholder"
          [ariaLabel]="ls.t().location_search_placeholder"
          optionLabel="name"
          appendTo="body"
          class="w-full"
          inputStyleClass="w-full"
        >
          <ng-template #item let-place>
            <div class="flex items-start gap-2 py-1">
              <i class="pi pi-map-marker text-primary-500 mt-1" aria-hidden="true"></i>
              <div class="flex flex-col min-w-0">
                <span class="font-medium truncate">{{ place.name }}</span>
                @if (place.address) {
                  <span class="text-sm text-surface-500 truncate">{{ place.address }}</span>
                }
              </div>
            </div>
          </ng-template>
        </p-autocomplete>
        @if (typedText(); as typed) {
          <p-button
            [label]="ls.translate('location_use_typed', { name: typed })"
            icon="pi pi-pencil"
            [text]="true"
            size="small"
            class="self-start"
            (onClick)="useTyped()"
          />
        }
        <small class="text-surface-500">{{ ls.t().location_search_hint }}</small>
      </div>
    } @else {
      <div class="flex flex-col gap-3">
        <div class="flex flex-col gap-2">
          <label for="locationName" class="text-sm font-medium">{{ ls.t().location_name }}</label>
          <div class="flex gap-2">
            <input
              pInputText
              id="locationName"
              class="w-full"
              maxlength="200"
              [ngModel]="name()"
              (ngModelChange)="rename($event)"
            />
            <p-button
              [label]="ls.t().location_other"
              icon="pi pi-times"
              severity="secondary"
              [outlined]="true"
              (onClick)="clear()"
            />
          </div>
          @if (address(); as address) {
            <small class="text-surface-500">{{ address }}</small>
          }
        </div>
        @if (showsMap()) {
          <div
            class="relative w-full h-[300px] rounded-lg overflow-hidden border border-surface-200 dark:border-surface-700 shadow-sm"
          >
            <div #mapContainer class="w-full h-full z-0"></div>
          </div>
          <small class="text-surface-500">{{ ls.t().location_map_hint }}</small>
        }
      </div>
    }
  `,
  styles: [
    `
      :host {
        display: block;
      }
    `,
  ],
})
export class LocationSelectorComponent {
  private readonly eventService = inject(EventService);
  private readonly googleMapsService = inject(GoogleMapsService);
  private readonly themeService = inject(ThemeService);
  readonly ls = inject(LanguageService);

  initialLatitude = input<number | null | undefined>();
  initialLongitude = input<number | null | undefined>();
  initialName = input<string | null | undefined>();

  locationChanged = output<LocationResult | null>();

  /** The search box: typed text, or the picked place while Optimus UI shows it. */
  readonly query = signal<string | PlaceDto>('');
  readonly suggestions = signal<PlaceDto[]>([]);
  readonly name = signal('');
  readonly address = signal<string | null>(null);
  readonly lat = signal<number | null>(null);
  readonly lng = signal<number | null>(null);
  readonly mapsLoaded = signal(false);

  readonly hasLocation = computed(() => this.name().trim().length > 0 || this.lat() !== null);
  readonly showsMap = computed(() => this.mapsLoaded() && this.lat() !== null && this.lng() !== null);
  readonly typedText = computed(() => {
    const query = this.query();
    return typeof query === 'string' ? query.trim() : '';
  });

  private readonly mapContainer = viewChild<ElementRef<HTMLElement>>('mapContainer');
  private readonly searches = new Subject<string>();
  private initialised = false;
  private map?: google.maps.Map;
  private mapElement?: HTMLElement;
  private mapDark?: boolean;
  private marker?: any; // google.maps.marker.AdvancedMarkerElement

  constructor() {
    this.searches
      .pipe(
        switchMap((query) => this.eventService.searchPlaces(query).pipe(catchError(() => of([])))),
        takeUntilDestroyed(inject(DestroyRef)),
      )
      .subscribe((places) => this.suggestions.set(places));

    this.googleMapsService
      .load()
      .pipe(take(1))
      .subscribe((loaded) => this.mapsLoaded.set(loaded));

    // The event's location, once it has loaded (an edited event); later input changes are our own emits.
    effect(() => {
      const name = this.initialName() ?? '';
      const lat = sanitizeCoordinate(this.initialLatitude());
      const lng = sanitizeCoordinate(this.initialLongitude());
      if (this.initialised || (!name && (lat === null || lng === null))) return;
      untracked(() => {
        this.initialised = true;
        this.name.set(name);
        const hasPoint = lat !== null && lng !== null;
        this.lat.set(hasPoint ? lat : null);
        this.lng.set(hasPoint ? lng : null);
      });
    });

    effect(() => {
      const container = this.mapContainer()?.nativeElement;
      const lat = this.lat();
      const lng = this.lng();
      const dark = this.themeService.isDark();
      if (container && lat !== null && lng !== null) {
        untracked(() => this.showOnMap(container, lat, lng, dark));
      }
    });
  }

  onQueryChange(value: string | PlaceDto): void {
    this.query.set(value ?? '');
  }

  search(event: AutoCompleteCompleteEvent): void {
    this.searches.next(event.query.trim());
  }

  select(event: AutoCompleteSelectEvent): void {
    const place = event.value as PlaceDto;
    this.set(place.name, place.address ?? null, place.latitude, place.longitude);
  }

  /** The typed text as the location's name, without a place on the map. */
  useTyped(): void {
    const typed = this.typedText();
    if (typed) this.set(typed, null, null, null);
  }

  rename(name: string): void {
    this.name.set(name);
    this.emit();
  }

  clear(): void {
    this.set('', null, null, null);
  }

  private set(name: string, address: string | null, lat: number | null, lng: number | null): void {
    this.initialised = true;
    this.name.set(name);
    this.address.set(address);
    this.lat.set(lat);
    this.lng.set(lng);
    this.query.set('');
    this.suggestions.set([]);
    this.emit();
  }

  private emit(): void {
    const name = this.name().trim();
    const lat = this.lat();
    const lng = this.lng();
    this.locationChanged.emit(name || lat !== null ? { name, lat, lng } : null);
  }

  /** A click or a dragged pin moves the spot; the name stays what the user chose. */
  private moveTo(lat: number, lng: number): void {
    this.lat.set(lat);
    this.lng.set(lng);
    this.emit();
  }

  private showOnMap(container: HTMLElement, lat: number, lng: number, dark: boolean): void {
    if (this.map && this.mapElement === container && this.mapDark === dark) {
      this.map.setCenter({ lat, lng });
      if (this.marker) this.marker.position = { lat, lng };
      return;
    }
    // A new container (the map was hidden) or another theme (colorScheme is fixed at creation): a new map.
    this.mapElement = container;
    this.mapDark = dark;
    this.marker = undefined;
    container.innerHTML = '';
    this.googleMapsService
      .getMapId()
      .pipe(take(1))
      .subscribe(async (mapId) => {
        const options: any = {
          center: { lat, lng },
          zoom: 16,
          mapId,
          colorScheme: dark
            ? (google.maps as any).ColorScheme.DARK
            : (google.maps as any).ColorScheme.LIGHT,
          mapTypeControl: false,
          streetViewControl: false,
          fullscreenControl: false,
        };
        this.map = new google.maps.Map(container, options);
        this.map.addListener('click', (e: google.maps.MapMouseEvent) => {
          if (e.latLng) this.moveTo(e.latLng.lat(), e.latLng.lng());
        });

        const markerLib = (await google.maps.importLibrary('marker')) as any;
        const marker = new markerLib.AdvancedMarkerElement({
          position: { lat: this.lat() ?? lat, lng: this.lng() ?? lng },
          map: this.map,
          gmpDraggable: true,
          title: this.name(),
        });
        marker.addListener('dragend', () => {
          const position = marker.position;
          if (!position) return;
          const markerLat = typeof position.lat === 'function' ? position.lat() : position.lat;
          const markerLng = typeof position.lng === 'function' ? position.lng() : position.lng;
          this.moveTo(markerLat, markerLng);
        });
        this.marker = marker;
      });
  }
}

/** Coordinates mangled by locale issues (a lost decimal point) are scaled back into range. */
export function sanitizeCoordinate(coord: number | null | undefined): number | null {
  if (coord === undefined || coord === null || Number.isNaN(coord)) return null;
  let fixed = coord;
  while (Math.abs(fixed) > 180) fixed /= 10;
  return fixed;
}
