import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { ButtonModule } from '@openng/optimus-ui/button';
import { MessageService } from '@openng/optimus-ui/api';
import { AuthService } from '../../core/auth/auth.service';
import { EmbeddedService } from '../../core/services/embedded.service';
import { LanguageService } from '../../core/services/language.service';
import { EventDto, EventResponseStatus } from '../../core/models/event.model';
import { TodayDto } from '../../core/models/today.model';
import { EventService } from '../events/services/event.service';
import { joinNames } from '../../core/services/birthday.service';
import { TodayService } from './services/today.service';
import { FriendlyDatePipe } from '../../shared/pipes/friendly-date.pipe';

/** localStorage key (per user) holding the day (yyyy-MM-dd) the strip was hidden. */
export const TODAY_DISMISSED_KEY = 'ssskl.todayDismissed.';

/**
 * "Vandaag" on the POS: today's events with your RSVP (answer right here) and the date polls you haven't
 * answered. Hidden until tomorrow with the close button. Members and admins in the browser; not kiosk accounts
 * (shared) or the mobile app, whose Kassa shows its own strip.
 */
@Component({
  selector: 'app-today-strip',
  imports: [DatePipe, RouterLink, ButtonModule, FriendlyDatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (visible(); as today) {
      <section class="today-strip mb-4 p-3 rounded-2xl border border-surface-200 dark:border-surface-700 bg-surface-0 dark:bg-surface-900"
               aria-labelledby="today-title">
        <div class="flex items-center justify-between gap-2 mb-2 px-1">
          <h2 id="today-title" class="text-base font-semibold m-0 flex items-center gap-2">
            <i class="pi pi-sun text-primary" aria-hidden="true"></i>{{ ls.t().today_title }}
          </h2>
          <p-button icon="pi pi-times" [text]="true" [rounded]="true" severity="secondary" size="small"
                    [ariaLabel]="ls.t().today_dismiss" (onClick)="dismiss(today.date)" />
        </div>

        <ul class="list-none m-0 p-0 flex gap-2 overflow-x-auto snap-x pb-1">
          @if (birthdayText(); as text) {
            <li class="today-item today-birthday snap-start shrink-0 w-72 max-w-[85vw] flex items-center gap-3 p-3 rounded-xl bg-surface-50 dark:bg-surface-800">
              <span class="grid place-items-center w-10 h-10 rounded-full bg-primary-100 dark:bg-primary-900 text-primary shrink-0" aria-hidden="true">
                <i class="pi pi-gift"></i>
              </span>
              <span class="flex flex-col min-w-0">
                <span class="text-xs font-semibold uppercase tracking-wide text-surface-600 dark:text-surface-300">{{ ls.t().birthday_today }}</span>
                <span class="font-semibold leading-snug line-clamp-2">{{ text }}</span>
              </span>
            </li>
          }
          @for (event of today.events; track event.id) {
            <li class="today-item today-event snap-start shrink-0 w-72 max-w-[85vw] flex flex-col gap-2 p-3 rounded-xl bg-surface-50 dark:bg-surface-800">
              <a [routerLink]="['/events', event.id]" class="flex items-start gap-3 text-inherit no-underline group">
                <span class="flex flex-col items-center justify-center rounded-lg bg-primary text-primary-contrast w-14 h-14 shrink-0">
                  @if (isRunning(event)) {
                    <span class="text-base font-bold uppercase text-center">{{ ls.t().today_now }}</span>
                  } @else {
                    <span class="text-lg font-bold leading-none">{{ event.startDateTime | date: 'HH:mm' }}</span>
                  }
                </span>
                <span class="flex flex-col min-w-0">
                  <span class="font-semibold truncate group-hover:underline">{{ event.title }}</span>
                  <span class="text-sm text-surface-600 dark:text-surface-300 truncate">
                    {{ ls.translate('today_until', { time: (event.endDateTime | date: 'HH:mm') ?? '' }) }}@if (event.locationName) { · {{ event.locationName }}}
                  </span>
                </span>
              </a>

              <div class="flex items-center gap-2 min-h-8">
                @if (event.userResponse === 'Accepted') {
                  <span class="rsvp text-sm font-medium text-green-700 dark:text-green-400 flex items-center gap-1">
                    <i class="pi pi-check-circle" aria-hidden="true"></i>{{ ls.t().today_going }}
                  </span>
                } @else if (event.userResponse === 'Declined') {
                  <span class="rsvp text-sm text-surface-600 dark:text-surface-300 flex items-center gap-1">
                    <i class="pi pi-times-circle" aria-hidden="true"></i>{{ ls.t().today_not_going }}
                  </span>
                } @else if (event.responsesClosed) {
                  <span class="rsvp text-sm text-surface-600 dark:text-surface-300">{{ ls.t().today_closed }}</span>
                } @else {
                  <span class="text-sm mr-auto">{{ ls.t().today_question }}</span>
                  @if (!event.isFull) {
                    <p-button size="small" [label]="ls.t().today_yes" icon="pi pi-check" [loading]="answering() === event.id"
                              [disabled]="!!answering()" (onClick)="respond(event, 'Accepted')" />
                  } @else {
                    <span class="text-sm text-surface-600 dark:text-surface-300">{{ ls.t().today_full }}</span>
                  }
                  <p-button size="small" severity="secondary" [outlined]="true" [label]="ls.t().today_no"
                            [disabled]="!!answering()" (onClick)="respond(event, 'Declined')" />
                }
              </div>
            </li>
          }

          @for (poll of today.openPolls; track poll.id) {
            <li class="today-item today-poll snap-start shrink-0 w-72 max-w-[85vw]">
              <a [routerLink]="['/events/polls', poll.id]"
                 class="flex items-center gap-3 h-full p-3 rounded-xl bg-surface-50 dark:bg-surface-800 text-inherit no-underline border border-transparent hover:border-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary">
                <span class="flex items-center justify-center rounded-lg bg-amber-100 text-amber-800 dark:bg-amber-900/40 dark:text-amber-200 w-14 h-14 shrink-0">
                  <i class="pi pi-calendar-clock text-xl" aria-hidden="true"></i>
                </span>
                <span class="flex flex-col min-w-0">
                  <span class="text-xs uppercase tracking-wide text-surface-500">{{ ls.t().today_poll }}</span>
                  <span class="font-semibold line-clamp-2">{{ poll.title }}</span>
                  <span class="text-sm text-surface-600 dark:text-surface-300">
                    @if (poll.deadline) {
                      {{ ls.translate('today_poll_deadline', { date: (poll.deadline | friendlyDate: 'dateTime') }) }}
                    } @else {
                      {{ ls.t().today_poll_no_deadline }}
                    }
                  </span>
                </span>
                <span class="sr-only">, {{ ls.t().today_poll_answer }}</span>
                <i class="pi pi-chevron-right ml-auto text-surface-500 text-sm" aria-hidden="true"></i>
              </a>
            </li>
          }
        </ul>
      </section>
    }
  `,
})
export class TodayStripComponent {
  private readonly todayService = inject(TodayService);
  private readonly events = inject(EventService);
  private readonly auth = inject(AuthService);
  private readonly embedded = inject(EmbeddedService);
  private readonly messages = inject(MessageService, { optional: true });
  readonly ls = inject(LanguageService);

  readonly today = signal<TodayDto | null>(null);
  readonly dismissedOn = signal<string | null>(null);
  /** The event whose RSVP is being saved. */
  readonly answering = signal<string | null>(null);

  /** Members and admins in the browser; kiosk accounts are shared, the app has its own strip. */
  readonly isMember = computed(() => {
    const roles = this.auth.currentUser()?.roles ?? [];
    return (roles.includes('User') || roles.includes('Admin')) && !roles.includes('Kiosk') && !this.embedded.isEmbedded;
  });

  /** "Gefeliciteerd, Sanne en Bram!", or a line for you when it is your own birthday. */
  readonly birthdayText = computed(() => {
    const birthdays = this.today()?.birthdays ?? [];
    if (birthdays.length === 0) return null;
    const me = this.auth.currentUser()?.id;
    if (birthdays.some(b => b.userId === me)) {
      const others = birthdays.filter(b => b.userId !== me).map(b => b.name);
      return others.length === 0
        ? this.ls.t().birthday_you
        : this.ls.translate('birthday_you_and', { names: joinNames(others) });
    }
    return this.ls.translate('birthday_congrats', { names: joinNames(birthdays.map(b => b.name)) });
  });

  readonly visible = computed(() => {
    const today = this.today();
    if (!this.isMember() || !today) return null;
    if (today.events.length === 0 && today.openPolls.length === 0 && (today.birthdays ?? []).length === 0) return null;
    return this.dismissedOn() === today.date ? null : today;
  });

  constructor() {
    effect(() => {
      const userId = this.auth.currentUser()?.id;
      if (userId && this.isMember()) {
        untracked(() => {
          this.dismissedOn.set(this.readDismissed(userId));
          this.load();
        });
      }
    });
  }

  isRunning(event: EventDto): boolean {
    return Date.parse(event.startDateTime) <= Date.now();
  }

  dismiss(date: string): void {
    this.dismissedOn.set(date);
    const userId = this.auth.currentUser()?.id;
    if (!userId) return;
    try {
      localStorage.setItem(TODAY_DISMISSED_KEY + userId, date);
    } catch {
      // Private mode: hidden for this visit only.
    }
  }

  respond(event: EventDto, status: 'Accepted' | 'Declined'): void {
    this.answering.set(event.id);
    this.events.rsvp(event.id, status as EventResponseStatus).subscribe({
      next: () => {
        this.answering.set(null);
        this.today.update(t => t && {
          ...t,
          events: t.events.map(e => e.id === event.id ? { ...e, userResponse: status as EventResponseStatus } : e),
        });
      },
      error: err => {
        this.answering.set(null);
        this.messages?.add({ severity: 'error', summary: this.ls.t().error, detail: err?.error?.detail ?? this.ls.t().today_rsvp_failed });
      },
    });
  }

  private readDismissed(userId: string): string | null {
    try {
      return localStorage.getItem(TODAY_DISMISSED_KEY + userId);
    } catch {
      return null;
    }
  }

  private load(): void {
    this.todayService.get().subscribe({
      next: today => this.today.set(today),
      // Nothing is better than an error on the POS.
      error: () => this.today.set(null),
    });
  }
}
