import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { ButtonModule } from '@openng/optimus-ui/button';
import { TagModule } from '@openng/optimus-ui/tag';
import { LanguageService } from '../../../core/services/language.service';
import { EventPollDto } from '../../../core/models/event-poll.model';
import { EventPollService } from '../services/event-poll.service';

/** The "Peilingen" section on the events page: open polls first; closed ones on request. Members only. */
@Component({
  selector: 'app-event-polls-section',
  imports: [DatePipe, RouterLink, ButtonModule, TagModule],
  template: `
    <section class="flex flex-col gap-3" aria-labelledby="polls-heading">
      <div class="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h2 id="polls-heading" class="text-xl font-bold m-0 text-surface-900 dark:text-surface-0">
            {{ ls.t().polls }}
          </h2>
          <p class="text-surface-500 m-0 text-sm">{{ ls.t().polls_desc }}</p>
        </div>
        <p-button
          [label]="ls.t().poll_new"
          icon="pi pi-calendar-plus"
          severity="secondary"
          [outlined]="true"
          routerLink="/events/polls/new"
        />
      </div>

      @if (loaded()) {
        @if (visiblePolls().length === 0) {
          <p class="text-surface-500 m-0 text-sm">{{ ls.t().poll_none }}</p>
        } @else {
          <ul class="list-none p-0 m-0 grid grid-cols-1 md:grid-cols-2 xl:grid-cols-3 gap-3">
            @for (poll of visiblePolls(); track poll.id) {
              <li>
                <a
                  [routerLink]="['/events/polls', poll.id]"
                  class="poll-card flex items-center gap-3 p-3 rounded-xl border no-underline h-full"
                  [class.poll-card-highlight]="needsAnswer(poll)"
                >
                  <i class="pi pi-calendar-plus text-xl text-primary-600 dark:text-primary-400" aria-hidden="true"></i>
                  <span class="flex flex-col min-w-0 flex-1">
                    <span class="font-bold truncate text-surface-900 dark:text-surface-0">{{ poll.title }}</span>
                    <span class="text-sm text-surface-600 dark:text-surface-300">
                      @if (!poll.votingClosed && poll.deadline) {
                        {{ ls.translate('poll_deadline', { date: (poll.deadline | date: 'd MMM, HH:mm') ?? '' }) }}
                      } @else {
                        {{ ls.translate('poll_respondents', { count: poll.respondentCount }) }}
                      }
                    </span>
                  </span>
                  <p-tag [value]="statusOf(poll)" [severity]="severityOf(poll)" />
                </a>
              </li>
            }
          </ul>
        }
        @if (closedCount() > 0) {
          <div>
            <p-button
              [label]="showClosed() ? ls.t().poll_hide_closed : ls.t().poll_show_closed"
              [text]="true"
              size="small"
              (onClick)="showClosed.set(!showClosed())"
            />
          </div>
        }
      }
    </section>
  `,
  styles: [
    `
      .poll-card {
        border-color: var(--p-surface-200);
        background: var(--p-surface-0);
      }
      :host-context(.app-dark) .poll-card {
        border-color: var(--p-surface-700);
        background: var(--p-surface-900);
      }
      .poll-card-highlight {
        border-color: var(--p-primary-300);
      }
      .poll-card:focus-visible {
        outline: 2px solid var(--p-primary-color);
        outline-offset: 2px;
      }
    `,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EventPollsSectionComponent implements OnInit {
  private readonly pollService = inject(EventPollService);
  readonly ls = inject(LanguageService);

  readonly polls = signal<EventPollDto[]>([]);
  readonly loaded = signal(false);
  readonly showClosed = signal(false);

  /** Open polls, and closed ones whose event you still have to plan; all of them with "show closed". */
  readonly visiblePolls = computed(() =>
    this.showClosed() ? this.polls() : this.polls().filter((p) => isActive(p)),
  );
  readonly closedCount = computed(() => this.polls().filter((p) => !isActive(p)).length);

  ngOnInit(): void {
    this.pollService.getPolls(0, 50).subscribe({
      next: (page) => {
        this.polls.set(page.items);
        this.loaded.set(true);
      },
      // The events still show; the section just stays empty.
      error: () => this.loaded.set(true),
    });
  }

  needsAnswer(poll: EventPollDto): boolean {
    return !poll.votingClosed && !poll.hasAnswered;
  }

  statusOf(poll: EventPollDto): string {
    if (poll.eventId) return this.ls.t().poll_event_created;
    if (poll.votingClosed) return this.ls.t().poll_closed;
    return poll.hasAnswered ? this.ls.t().poll_answered : this.ls.t().poll_not_answered;
  }

  severityOf(poll: EventPollDto): 'success' | 'secondary' | 'info' | 'warn' {
    if (poll.eventId) return 'success';
    if (poll.votingClosed) return 'secondary';
    return poll.hasAnswered ? 'info' : 'warn';
  }
}

function isActive(poll: EventPollDto): boolean {
  return !poll.isClosed || (poll.canManage && !poll.eventId);
}
