import {
  Component,
  ChangeDetectionStrategy,
  inject,
  signal,
  computed,
  viewChild,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, RouterModule } from '@angular/router';
import { CardModule } from '@openng/optimus-ui/card';
import { DataViewModule, DataViewLazyLoadEvent } from '@openng/optimus-ui/dataview';
import { ButtonModule } from '@openng/optimus-ui/button';
import { MenuModule } from '@openng/optimus-ui/menu';
import { MenuItem } from '@openng/optimus-ui/api';
import { TagModule } from '@openng/optimus-ui/tag';
import { EventService } from './services/event.service';
import { LanguageService } from '../../core/services/language.service';
import { AuthService } from '../../core/auth/auth.service';
import { EventDto } from '../../core/models/event.model';
import { ProgressSpinnerModule } from '@openng/optimus-ui/progressspinner';
import { AvatarModule } from '@openng/optimus-ui/avatar';
import { ResolveApiUrlPipe } from '../../shared/pipes/resolve-api-url.pipe';
import { CalendarFeedComponent } from './calendar-feed/calendar-feed.component';
import { EventPollsSectionComponent } from './polls/event-polls-section.component';
import { UserProfileDrawerService } from '../../core/services/user-profile-drawer.service';
import { FilterChipOption, FilterChipsComponent } from '../../shared/components/filter-chips/filter-chips.component';
import { FriendlyDatePipe } from '../../shared/pipes/friendly-date.pipe';
import { LoadErrorComponent } from '../../shared/components/load-error/load-error.component';

type EventPeriod = 'upcoming' | 'all';

@Component({
  selector: 'app-events',
  imports: [
    CommonModule,
    RouterModule,
    CardModule,
    DataViewModule,
    ButtonModule,
    MenuModule,
    TagModule,
    ProgressSpinnerModule,
    AvatarModule,
    ResolveApiUrlPipe,
    CalendarFeedComponent,
    EventPollsSectionComponent,
    FilterChipsComponent,
    FriendlyDatePipe,
    LoadErrorComponent,
  ],
  template: `
    <div class="flex flex-col gap-6">
      <div class="flex flex-col md:flex-row justify-between items-start md:items-center gap-4">
        <div>
          <h1 class="text-3xl font-bold m-0 text-surface-900 dark:text-surface-0">
            {{ ls.t().events }}
          </h1>
          <p class="text-surface-500 m-0">{{ ls.t().no_events_desc }}</p>
        </div>
        <div class="flex flex-wrap items-center gap-3">
          <app-filter-chips
            [options]="periodOptions()"
            [label]="ls.t().events_period"
            [value]="futureOnly ? 'upcoming' : 'all'"
            (valueChange)="setPeriod($event)"
          />
          @if (canCreate()) {
            <p-button
              [label]="ls.t().create_event"
              icon="pi pi-plus"
              [routerLink]="['/events/new']"
              severity="primary"
            />
          }
          @if (authService.isAuthenticated()) {
            <p-button
              icon="pi pi-ellipsis-v"
              severity="secondary"
              [outlined]="true"
              [rounded]="true"
              [ariaLabel]="ls.t().more_actions"
              aria-haspopup="menu"
              (onClick)="actionsMenu.toggle($event)"
            />
            <p-menu #actionsMenu [model]="actionItems()" [popup]="true" appendTo="body" />
            <app-calendar-feed #calendarFeed [autoOpen]="openCalendar" [showButton]="false" />
          }
        </div>
      </div>

      <!-- Date polls are for members only (the API refuses guests). -->
      @if (canPoll()) {
        <app-event-polls-section />
      }

      <p-data-view
        [value]="events()"
        layout="grid"
        [paginator]="totalRecords() > rows"
        paginatorStyleClass="mt-6"
        [rows]="rows"
        [totalRecords]="totalRecords()"
        [lazy]="true"
        (onLazyLoad)="onLazyLoad($event)"
        [loading]="loading()"
      >
        <ng-template #grid let-items>
          <div class="grid grid-cols-12 gap-6">
            @for (event of items; track event.id) {
              <div class="col-span-12 sm:col-span-6 lg:col-span-4 xl:col-span-3">
                <!-- The title is the card's link; its ::after covers the card, so the whole card stays clickable. -->
                <p-card
                  [class]="
                    'event-card relative h-full overflow-hidden hover:shadow-lg transition-all duration-300 border border-surface-200 dark:border-surface-700 ' +
                    (isPassed(event.endDateTime) ? 'opacity-60 grayscale-[0.5]' : '')
                  "
                >
                  <!-- pTemplate, not #header: p-data-view would take a #header inside it as its own header. -->
                  <ng-template pTemplate="header">
                    <div
                      class="relative h-48 w-full bg-surface-100 dark:bg-surface-800 flex items-center justify-center"
                    >
                      @if (event.imageUrl) {
                        <!-- Decorative: the title below names the event -->
                        <img
                          [src]="event.imageUrl | resolveApiUrl"
                          alt=""
                          class="w-full h-full object-cover"
                        />
                      } @else {
                        <!-- No image: a date block on the brand colour instead of an empty grey box -->
                        <div class="date-cover w-full h-full flex items-center justify-center" aria-hidden="true">
                          <div class="date-block flex flex-col items-center leading-none">
                            <span class="text-sm font-bold uppercase tracking-widest">{{ (event.startDateTime | date: 'MMM')?.replace('.', '') }}</span>
                            <span class="text-5xl font-extrabold my-1">{{ event.startDateTime | date: 'd' }}</span>
                            <span class="text-sm font-semibold">{{ event.startDateTime | date: 'EEEE' }}</span>
                          </div>
                        </div>
                      }
                      <div class="absolute top-3 left-3">
                        @if (isPassed(event.endDateTime)) {
                          <p-tag
                            severity="secondary"
                            icon="pi pi-history"
                            [value]="ls.t().past"
                          ></p-tag>
                        }
                      </div>
                      <div class="absolute top-3 right-3">
                        @if (event.userResponse === 'Accepted') {
                          <p-tag
                            severity="success"
                            class="event-response-tag event-response-tag-success"
                            icon="pi pi-check"
                            [value]="ls.t().event_response_accepted"
                          ></p-tag>
                        } @else if (event.userResponse === 'Declined') {
                          <p-tag
                            severity="danger"
                            class="event-response-tag event-response-tag-danger"
                            icon="pi pi-times"
                            [value]="ls.t().event_response_declined"
                          ></p-tag>
                        }
                      </div>
                    </div>
                  </ng-template>

                  <div class="flex flex-col gap-3">
                    <h2
                      class="text-xl font-bold m-0 text-surface-900 dark:text-surface-0 line-clamp-1"
                    >
                      <a class="card-link" [routerLink]="['/events', event.id]">{{ event.title }}</a>
                    </h2>

                    <div class="flex items-center gap-2 text-surface-500 text-sm">
                      <i class="pi pi-clock" aria-hidden="true"></i>
                      <span>{{ event.startDateTime | friendlyDate }}</span>
                    </div>

                    @if (event.locationName) {
                      <div class="flex items-center gap-2 text-surface-500 text-sm">
                        <i class="pi pi-map-marker text-primary-500" aria-hidden="true"></i>
                        <span class="truncate">{{ event.locationName }}</span>
                      </div>
                    }

                    <div
                      class="flex mt-2 pt-4 border-t border-surface-200 dark:border-surface-700"
                      [class.justify-between]="event.acceptedUsers.length > 0"
                      [class.justify-center]="event.acceptedUsers.length === 0"
                      [class.items-center]="true"
                    >
                      <div class="avatars relative flex -space-x-2">
                        @for (user of event.acceptedUsers.slice(0, 3); track user.userId) {
                          <p-avatar
                            [image]="(user.profilePictureUrl | resolveApiUrl) || undefined"
                            [label]="
                              !user.profilePictureUrl
                                ? $safeNavigationMigration(user.userName?.substring(0, 1))
                                : undefined
                            "
                            shape="circle"
                            size="normal"
                            class="ring-2 ring-surface-0 dark:ring-surface-900 cursor-pointer"
                            [title]="user.userName"
                            (click)="
                              $event.stopPropagation();
                              $event.preventDefault();
                              drawerService.open(user.userId)
                            "
                          ></p-avatar>
                        }
                        @if (event.acceptedUsers.length > 3) {
                          <div
                            class="flex h-8 w-8 rounded-full ring-2 ring-surface-0 dark:ring-surface-900 bg-surface-200 dark:bg-surface-700 items-center justify-center text-xs font-bold text-surface-600 dark:text-surface-300"
                          >
                            +{{ event.acceptedUsers.length - 3 }}
                          </div>
                        }
                      </div>
                      <span class="text-xs text-surface-500 whitespace-nowrap"
                        >{{ event.acceptedUsers.length }} {{ ls.t().attendees.toLowerCase() }}</span
                      >
                    </div>
                  </div>
                </p-card>
              </div>
            }
          </div>
        </ng-template>

        <ng-template #emptymessage>
          @if (loadError()) {
            <app-load-error [retrying]="loading()" (retry)="loadEvents()" />
          } @else {
            <div
              class="flex flex-col items-center justify-center p-12 text-surface-500 bg-surface-50 dark:bg-surface-800/50 rounded-xl border border-dashed border-surface-300 dark:border-surface-600 w-full"
            >
              <i class="pi pi-calendar-times text-6xl mb-4 opacity-20"></i>
              <p class="text-lg font-medium">{{ ls.t().no_events }}</p>
            </div>
          }
        </ng-template>
      </p-data-view>
    </div>
  `,
  styles: [
    `
      /* Stretched link: the title's ::after covers the card; the avatars sit above it and open profiles. */
      .card-link { color: inherit; text-decoration: none; }
      .card-link::after { content: ''; position: absolute; inset: 0; z-index: 1; }
      .card-link:focus-visible { outline: none; }
      :host ::ng-deep .event-card:has(.card-link:focus-visible) {
        outline: 2px solid var(--p-primary-500);
        outline-offset: 3px;
      }
      .avatars { z-index: 2; }
      .date-cover {
        background: linear-gradient(135deg, var(--p-primary-600), var(--p-primary-900));
        color: #fff;
      }

      :host ::ng-deep .p-dataview-content {
        background: transparent !important;
        border: none !important;
      }

      :host ::ng-deep .event-response-tag {
        border: 1px solid rgba(255, 255, 255, 0.9);
        border-radius: 9999px;
        box-shadow: 0 2px 8px rgba(0, 0, 0, 0.55);
        color: #ffffff;
        font-weight: 700;
        text-shadow: 0 1px 2px rgba(0, 0, 0, 0.45);
      }

      :host ::ng-deep .event-response-tag-success {
        background: #166534;
      }

      :host ::ng-deep .event-response-tag-danger {
        background: #991b1b;
      }
    `,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class EventsComponent {
  private readonly eventService = inject(EventService);
  readonly authService = inject(AuthService);
  drawerService = inject(UserProfileDrawerService);
  ls = inject(LanguageService);

  /** ?calendar=1 (from the onboarding checklist) opens the calendar feed dialog. */
  readonly openCalendar = inject(ActivatedRoute).snapshot.queryParamMap.get('calendar') === '1';

  events = signal<EventDto[]>([]);
  totalRecords = signal<number>(0);
  loading = signal<boolean>(false);
  /** The last load failed: the list shows an error with a retry instead of "no events". */
  loadError = signal(false);
  canCreate = computed(() => {
    const user = this.authService.currentUser();
    if (!user) return false;
    return user.roles.includes('Admin') || user.roles.includes('User');
  });

  /** Date polls: members, unless polls are switched off (Globale instellingen → Functies). */
  readonly canPoll = computed(() =>
    this.canCreate() && !(this.authService.currentUser()?.disabledFeatures ?? []).includes('eventPolls'));

  private readonly calendarFeed = viewChild<CalendarFeedComponent>('calendarFeed');

  /** The actions under the "..." button: the calendar feed and, for members, a new date poll. */
  actionItems = computed<MenuItem[]>(() => {
    const t = this.ls.t();
    const items: MenuItem[] = [
      { label: t.calendar_subscribe, icon: 'pi pi-calendar-plus', command: () => this.calendarFeed()?.open() },
    ];
    if (this.canPoll()) {
      items.push({ label: t.poll_new, icon: 'pi pi-check-square', routerLink: '/events/polls/new' });
    }
    return items;
  });

  rows = 12;
  first = 0;
  futureOnly = true;

  readonly periodOptions = computed<FilterChipOption<EventPeriod>[]>(() => [
    { value: 'upcoming', label: this.ls.t().events_upcoming },
    { value: 'all', label: this.ls.t().events_all },
  ]);

  setPeriod(period: EventPeriod): void {
    const futureOnly = period === 'upcoming';
    if (futureOnly !== this.futureOnly) {
      this.futureOnly = futureOnly;
      this.first = 0;
      this.loadEvents();
    }
  }

  isPassed(date?: string): boolean {
    if (!date) return false;
    return new Date(date) < new Date();
  }

  onLazyLoad(event: DataViewLazyLoadEvent): void {
    this.first = event.first ?? 0;
    this.rows = event.rows ?? 12;
    this.loadEvents();
  }

  loadEvents(): void {
    this.loading.set(true);
    this.eventService.getEvents(this.first, this.rows, this.futureOnly).subscribe({
      next: (response) => {
        this.events.set(response.items);
        this.totalRecords.set(response.totalCount);
        this.loadError.set(false);
        this.loading.set(false);
      },
      error: () => {
        this.events.set([]);
        this.loadError.set(true);
        this.loading.set(false);
      },
    });
  }
}
