import { ChangeDetectionStrategy, Component, OnInit, inject, input, signal } from '@angular/core';
import { ButtonModule } from '@openng/optimus-ui/button';
import { DialogModule } from '@openng/optimus-ui/dialog';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { MessageService } from '@openng/optimus-ui/api';
import { EventService } from '../services/event.service';
import { LanguageService } from '../../../core/services/language.service';
import { UrlService } from '../../../core/services/url.service';
import { CalendarFeedDto } from '../../../core/models/event.model';

/**
 * "Abonneren in agenda": the signed-in user's personal calendar feed, with a webcal link that opens the phone's
 * calendar app, a copy button and a way to replace the link when it leaked.
 */
@Component({
  selector: 'app-calendar-feed',
  imports: [ButtonModule, DialogModule, InputTextModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (showButton()) {
      <p-button
        [label]="ls.t().calendar_subscribe"
        icon="pi pi-calendar-plus"
        [outlined]="true"
        severity="secondary"
        (onClick)="open()"
      />
    }

    <p-dialog
      [header]="ls.t().calendar_subscribe"
      [visible]="visible()"
      (visibleChange)="visible.set($event)"
      [modal]="true"
      [dismissableMask]="true"
      [draggable]="false"
      [style]="{ width: 'min(92vw, 520px)' }"
    >
      <div class="flex flex-col gap-4">
        <p class="m-0 text-surface-600 dark:text-surface-300">{{ ls.t().calendar_subscribe_hint }}</p>

        @if (error()) {
          <p class="m-0 text-red-600 dark:text-red-400" role="alert">{{ ls.t().load_failed }}</p>
        } @else if (feedUrl(); as url) {
          <label for="calendarFeedUrl" class="sr-only">{{ ls.t().calendar_feed_url }}</label>
          <div class="flex gap-2">
            <input pInputText id="calendarFeedUrl" class="w-full min-w-0" [value]="url" readonly (focus)="$any($event.target).select()" />
            <p-button icon="pi pi-copy" [ariaLabel]="ls.t().copy_link" severity="secondary" (onClick)="copy(url)" />
          </div>
          <div class="flex flex-wrap gap-2">
            <a class="p-button no-underline" [href]="webcalUrl()">
              <i class="pi pi-calendar" aria-hidden="true"></i>
              <span class="p-button-label">{{ ls.t().calendar_open }}</span>
            </a>
            <p-button
              [label]="ls.t().calendar_new_link"
              icon="pi pi-refresh"
              [text]="true"
              severity="secondary"
              [loading]="resetting()"
              (onClick)="reset()"
            />
          </div>
          <small class="text-surface-500">{{ ls.t().calendar_private_hint }}</small>
        } @else {
          <div class="flex justify-center p-4" [attr.aria-label]="ls.t().loading">
            <i class="pi pi-spin pi-spinner text-2xl text-surface-500" aria-hidden="true"></i>
          </div>
        }
      </div>
    </p-dialog>
  `,
})
export class CalendarFeedComponent implements OnInit {
  private readonly eventService = inject(EventService);
  private readonly urlService = inject(UrlService);
  private readonly messageService = inject(MessageService);
  readonly ls = inject(LanguageService);

  readonly visible = signal(false);
  readonly feedUrl = signal<string | null>(null);
  readonly error = signal(false);
  readonly resetting = signal(false);

  /** Opens the dialog straight away (the onboarding checklist links to /events?calendar=1). */
  readonly autoOpen = input(false);

  /** False when a menu elsewhere opens the dialog through open(). */
  readonly showButton = input(true);

  ngOnInit(): void {
    if (this.autoOpen()) this.open();
  }

  /** The same feed as webcal://, which calendar apps open as a subscription. */
  webcalUrl(): string {
    return (this.feedUrl() ?? '').replace(/^https?:\/\//, 'webcal://');
  }

  open(): void {
    this.visible.set(true);
    if (this.feedUrl()) return;
    this.error.set(false);
    this.eventService.getCalendarFeed().subscribe({
      next: (feed) => this.feedUrl.set(this.absolute(feed)),
      error: () => this.error.set(true),
    });
  }

  reset(): void {
    this.resetting.set(true);
    this.eventService.resetCalendarFeed().subscribe({
      next: (feed) => {
        this.resetting.set(false);
        this.feedUrl.set(this.absolute(feed));
        this.messageService.add({ severity: 'success', summary: this.ls.t().success, detail: this.ls.t().calendar_link_replaced });
      },
      error: () => {
        this.resetting.set(false);
        this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().update_failed });
      },
    });
  }

  copy(url: string): void {
    navigator.clipboard
      ?.writeText(url)
      .then(() => this.messageService.add({ severity: 'success', summary: this.ls.t().success, detail: this.ls.t().link_copied }))
      .catch(() => this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().copy_failed }));
  }

  private absolute(feed: CalendarFeedDto): string {
    const resolved = this.urlService.resolveApiUrl(feed.path) ?? feed.path;
    return resolved.startsWith('/') ? `${window.location.origin}${resolved}` : resolved;
  }
}
