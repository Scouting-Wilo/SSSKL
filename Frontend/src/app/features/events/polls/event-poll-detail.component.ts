import { ChangeDetectionStrategy, Component, computed, inject, LOCALE_ID, OnInit, signal } from '@angular/core';
import { DatePipe, LowerCasePipe } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { DialogModule } from '@openng/optimus-ui/dialog';
import { RadioButtonModule } from '@openng/optimus-ui/radiobutton';
import { TagModule } from '@openng/optimus-ui/tag';
import { ProgressSpinnerModule } from '@openng/optimus-ui/progressspinner';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { Title } from '@angular/platform-browser';
import { LanguageService } from '../../../core/services/language.service';
import { EventPollAnswer, EventPollDto, EventPollOptionDto } from '../../../core/models/event-poll.model';
import { EventPollService } from '../services/event-poll.service';

interface AnswerChoice {
  value: EventPollAnswer;
  label: 'poll_yes' | 'poll_maybe' | 'poll_no';
  icon: string;
}

/**
 * A date poll (events/polls/:id): Ja / Misschien / Nee per date, with who answered what. Its creator and admins
 * close it on a date and then plan the event in the event form (events/new?pollId=).
 */
@Component({
  selector: 'app-event-poll-detail',
  imports: [
    DatePipe,
    LowerCasePipe,
    RouterLink,
    ReactiveFormsModule,
    ButtonModule,
    CardModule,
    DialogModule,
    RadioButtonModule,
    TagModule,
    ProgressSpinnerModule,
  ],
  template: `
    <div class="max-w-3xl mx-auto flex flex-col gap-6">
      <div class="flex items-center gap-3">
        <p-button
          icon="pi pi-arrow-left"
          [text]="true"
          severity="secondary"
          routerLink="/events"
          [ariaLabel]="ls.t().events"
        />
        <h1 class="text-3xl font-bold m-0 text-surface-900 dark:text-surface-0">
          {{ poll()?.title ?? ls.t().poll }}
        </h1>
      </div>

      @if (notFound()) {
        <p class="text-surface-500">{{ ls.t().poll_not_found }}</p>
      } @else if (!poll()) {
        <div class="flex justify-center p-8"><p-progress-spinner [ariaLabel]="ls.t().loading" /></div>
      } @else {
        @let p = poll()!;
        <p-card>
          <div class="flex flex-col gap-3">
            <div class="flex flex-wrap items-center gap-2 text-surface-600 dark:text-surface-300">
              <span>{{ ls.translate('poll_by', { name: p.creatorName }) }}</span>
              <p-tag [value]="status()" [severity]="p.eventId ? 'success' : p.isClosed ? 'secondary' : 'info'" />
              <span class="text-sm">{{ ls.translate('poll_respondents', { count: p.respondentCount }) }}</span>
            </div>
            @if (p.description) {
              <p class="m-0 whitespace-pre-line text-surface-800 dark:text-surface-100">{{ p.description }}</p>
            }
            @if (!p.isClosed && p.deadline) {
              <p class="m-0 font-bold flex items-center gap-2">
                <i class="pi pi-clock" aria-hidden="true"></i>
                @if (p.votingClosed) {
                  {{ ls.t().poll_deadline_passed }}
                } @else {
                  {{ ls.translate('poll_deadline', { date: (p.deadline | date: 'EEEE d MMMM, HH:mm') ?? '' }) }}
                }
              </p>
            }
            @if (p.eventId) {
              <div class="flex flex-wrap items-center gap-3 p-3 rounded-lg bg-primary-50 dark:bg-primary-950">
                <i class="pi pi-check-circle text-primary-700 dark:text-primary-300" aria-hidden="true"></i>
                <span class="font-bold">{{ ls.t().poll_event_created }}</span>
                <p-button [label]="ls.t().poll_view_event" size="small" [routerLink]="['/events', p.eventId]" />
              </div>
            } @else if (p.isClosed && p.canManage) {
              <div>
                <p-button [label]="ls.t().poll_create_event" icon="pi pi-calendar-plus" (onClick)="createEvent()" />
              </div>
            }
          </div>
        </p-card>

        <section class="flex flex-col gap-3" aria-labelledby="poll-dates-heading">
          <h2 id="poll-dates-heading" class="text-xl font-bold m-0">{{ ls.t().poll_answer_hint }}</h2>
          <ul class="list-none p-0 m-0 flex flex-col gap-3">
            @for (option of p.options; track option.id) {
              <li
                class="option p-4 rounded-xl border flex flex-col gap-3"
                [class.option-chosen]="option.id === p.chosenOptionId"
              >
                <div class="flex flex-wrap items-center justify-between gap-2">
                  <span class="font-bold text-surface-900 dark:text-surface-0">{{ dateText(option) }}</span>
                  @if (option.id === p.chosenOptionId) {
                    <p-tag [value]="ls.t().poll_chosen" severity="success" icon="pi pi-check" />
                  } @else if (isBest(option)) {
                    <p-tag [value]="ls.t().poll_most_yes" severity="info" />
                  }
                </div>
                <div class="text-sm text-surface-600 dark:text-surface-300">
                  {{ option.yesCount }} {{ ls.t().poll_yes | lowercase }} ·
                  {{ option.maybeCount }} {{ ls.t().poll_maybe | lowercase }} ·
                  {{ option.noCount }} {{ ls.t().poll_no | lowercase }}
                </div>
                @if (!p.votingClosed) {
                  <div
                    class="grid grid-cols-3 gap-2"
                    role="group"
                    [attr.aria-label]="ls.translate('poll_answers_for', { date: dateText(option) })"
                  >
                    @for (choice of choices; track choice.value) {
                      <p-button
                        [label]="ls.t()[choice.label]"
                        [icon]="choice.icon"
                        styleClass="w-full"
                        [outlined]="option.userAnswer !== choice.value"
                        [severity]="severityOf(choice.value)"
                        [ariaPressed]="option.userAnswer === choice.value"
                        [disabled]="busyOption() === option.id"
                        (onClick)="answer(option, choice.value)"
                      />
                    }
                  </div>
                }
                @if (option.yesUsers.length || option.maybeUsers.length || option.noUsers.length) {
                  <dl class="m-0 text-sm flex flex-col gap-1">
                    @if (option.yesUsers.length) {
                      <div class="flex gap-1"><dt class="font-bold">{{ ls.t().poll_yes }}:</dt><dd class="m-0">{{ names(option.yesUsers) }}</dd></div>
                    }
                    @if (option.maybeUsers.length) {
                      <div class="flex gap-1"><dt class="font-bold">{{ ls.t().poll_maybe }}:</dt><dd class="m-0">{{ names(option.maybeUsers) }}</dd></div>
                    }
                    @if (option.noUsers.length) {
                      <div class="flex gap-1"><dt class="font-bold">{{ ls.t().poll_no }}:</dt><dd class="m-0">{{ names(option.noUsers) }}</dd></div>
                    }
                  </dl>
                }
              </li>
            }
          </ul>
        </section>

        @if (p.canManage) {
          <div class="flex flex-wrap gap-3">
            @if (!p.isClosed) {
              <p-button [label]="ls.t().poll_close" icon="pi pi-check-square" (onClick)="openClose()" />
              <p-button
                [label]="ls.t().poll_edit"
                icon="pi pi-pencil"
                severity="secondary"
                [outlined]="true"
                [routerLink]="['/events/polls', p.id, 'edit']"
              />
            }
            <p-button
              [label]="ls.t().poll_delete"
              icon="pi pi-trash"
              severity="danger"
              [outlined]="true"
              (onClick)="deletePoll()"
            />
          </div>
        }

        <p-dialog
          [header]="ls.t().poll_close_title"
          [visible]="closeVisible()"
          (visibleChange)="closeVisible.set($event)"
          [modal]="true"
          [style]="{ width: '480px' }"
          [breakpoints]="{ '768px': '92vw' }"
        >
          <fieldset class="border-0 p-0 m-0 flex flex-col gap-3">
            <legend class="sr-only">{{ ls.t().poll_close_title }}</legend>
            @for (option of p.options; track option.id) {
              <div class="flex items-center gap-2">
                <p-radiobutton [inputId]="'close-' + option.id" [value]="option.id" [formControl]="closeChoice" />
                <label [for]="'close-' + option.id">
                  {{ dateText(option) }}
                  <span class="text-surface-500 text-sm">({{ option.yesCount }} {{ ls.t().poll_yes | lowercase }})</span>
                </label>
              </div>
            }
          </fieldset>
          <ng-template #footer>
            <p-button [label]="ls.t().cancel" [text]="true" severity="secondary" (onClick)="closeVisible.set(false)" />
            <p-button
              [label]="ls.t().poll_close_confirm"
              [disabled]="closeChoice.invalid || closing()"
              [loading]="closing()"
              (onClick)="confirmClose()"
            />
          </ng-template>
        </p-dialog>
      }
    </div>
  `,
  styles: [
    `
      .option {
        border-color: var(--p-surface-200);
      }
      :host-context(.app-dark) .option {
        border-color: var(--p-surface-700);
      }
      .option-chosen {
        border-color: var(--p-primary-500);
        border-width: 2px;
      }
    `,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class EventPollDetailComponent implements OnInit {
  private readonly pollService = inject(EventPollService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);
  private readonly confirmation = inject(ConfirmationService);
  private readonly title = inject(Title);
  private readonly datePipe = new DatePipe(inject(LOCALE_ID));
  readonly ls = inject(LanguageService);

  readonly choices: AnswerChoice[] = [
    { value: 'Yes', label: 'poll_yes', icon: 'pi pi-check' },
    { value: 'Maybe', label: 'poll_maybe', icon: 'pi pi-question' },
    { value: 'No', label: 'poll_no', icon: 'pi pi-times' },
  ];

  readonly poll = signal<EventPollDto | null>(null);
  readonly notFound = signal(false);
  readonly busyOption = signal<string | null>(null);
  readonly closeVisible = signal(false);
  readonly closing = signal(false);
  readonly closeChoice = new FormControl<string | null>(null, Validators.required);

  readonly status = computed(() => {
    const p = this.poll();
    if (!p) return '';
    if (p.eventId) return this.ls.t().poll_event_created;
    return p.isClosed ? this.ls.t().poll_closed : this.ls.t().poll_open;
  });

  /** The most yes answers of an open poll (none while nobody said yes). */
  private readonly mostYes = computed(() => {
    const p = this.poll();
    if (!p || p.isClosed) return 0;
    return Math.max(0, ...p.options.map((o) => o.yesCount));
  });

  private id = '';

  ngOnInit(): void {
    this.id = this.route.snapshot.paramMap.get('id') ?? '';
    this.load();
  }

  load(): void {
    this.pollService.getPoll(this.id).subscribe({
      next: (poll) => {
        this.poll.set(poll);
        this.title.setTitle(`${poll.title} - SSSKL`);
      },
      error: (err: HttpErrorResponse) => {
        if (err.status === 404) {
          this.notFound.set(true);
          return;
        }
        this.messages.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().poll_load_failed });
      },
    });
  }

  isBest(option: EventPollOptionDto): boolean {
    return this.mostYes() > 0 && option.yesCount === this.mostYes();
  }

  severityOf(answer: EventPollAnswer): 'success' | 'warn' | 'danger' {
    return answer === 'Yes' ? 'success' : answer === 'Maybe' ? 'warn' : 'danger';
  }

  names(users: { userName: string }[]): string {
    return users.map((u) => u.userName).join(', ');
  }

  /** "za 19 dec 2026, 19:00" with "– 22:00" (or the end's date on another day). */
  dateText(option: EventPollOptionDto): string {
    const start = new Date(option.startDateTime);
    const text = this.datePipe.transform(start, 'EEE d MMM yyyy, HH:mm') ?? '';
    if (!option.endDateTime) return text;
    const end = new Date(option.endDateTime);
    const sameDay = start.toDateString() === end.toDateString();
    return `${text} – ${this.datePipe.transform(end, sameDay ? 'HH:mm' : 'EEE d MMM, HH:mm')}`;
  }

  answer(option: EventPollOptionDto, answer: EventPollAnswer): void {
    if (option.userAnswer === answer || this.busyOption()) return;
    this.busyOption.set(option.id);
    this.pollService.answer(this.id, option.id, answer).subscribe({
      next: (poll) => {
        this.poll.set(poll);
        this.busyOption.set(null);
      },
      error: (err: HttpErrorResponse) => {
        this.busyOption.set(null);
        const detail = err.status === 409 && err.error?.detail ? err.error.detail : this.ls.t().poll_answer_failed;
        this.messages.add({ severity: 'error', summary: this.ls.t().error, detail });
        if (err.status === 409) this.load();
      },
    });
  }

  openClose(): void {
    const p = this.poll();
    if (!p) return;
    const best = p.options.find((o) => this.isBest(o));
    this.closeChoice.setValue(best?.id ?? null);
    this.closeVisible.set(true);
  }

  confirmClose(): void {
    const optionId = this.closeChoice.value;
    if (!optionId) return;
    this.closing.set(true);
    this.pollService.close(this.id, optionId).subscribe({
      next: (poll) => {
        this.poll.set(poll);
        this.closing.set(false);
        this.closeVisible.set(false);
        this.messages.add({ severity: 'success', summary: this.ls.t().success, detail: this.ls.t().poll_closed_toast });
      },
      error: () => {
        this.closing.set(false);
        this.messages.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().poll_close_failed });
      },
    });
  }

  /** The event form, filled in from the poll and its chosen date. */
  createEvent(): void {
    void this.router.navigate(['/events/new'], { queryParams: { pollId: this.id } });
  }

  deletePoll(): void {
    this.confirmation.confirm({
      header: this.ls.t().confirm_delete_title,
      message: this.ls.t().poll_delete_confirm,
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: this.ls.t().delete,
      rejectLabel: this.ls.t().cancel,
      acceptButtonStyleClass: 'p-button-danger',
      rejectButtonStyleClass: 'p-button-text p-button-secondary',
      accept: () =>
        this.pollService.deletePoll(this.id).subscribe({
          next: () => {
            this.messages.add({ severity: 'success', summary: this.ls.t().success, detail: this.ls.t().poll_deleted });
            void this.router.navigate(['/events']);
          },
          error: () => this.messages.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().poll_delete_failed }),
        }),
    });
  }
}
