import {
  Component,
  ChangeDetectionStrategy,
  inject,
  signal,
  OnInit,
  computed,
  ElementRef,
  viewChild,
  effect,
} from '@angular/core';
import { CommonModule, DOCUMENT } from '@angular/common';
import { GoogleMapsService } from '../../../core/services/google-maps.service';
import { ThemeService } from '../../../core/services/theme.service';
import { take } from 'rxjs';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { TagModule } from '@openng/optimus-ui/tag';
import { DividerModule } from '@openng/optimus-ui/divider';
import { DialogModule } from '@openng/optimus-ui/dialog';
import { MenuModule } from '@openng/optimus-ui/menu';
import { EventService } from '../services/event.service';
import { LanguageService } from '../../../core/services/language.service';
import { AuthService } from '../../../core/auth/auth.service';
import {
  EventAnswer,
  EventDto,
  EventResponseStatus,
  eventOrganisers,
  isEventOrganiser,
} from '../../../core/models/event.model';
import { ProgressSpinnerModule } from '@openng/optimus-ui/progressspinner';
import { ConfirmationService, MenuItem, MessageService } from '@openng/optimus-ui/api';
import { Title } from '@angular/platform-browser';
import { environment } from '../../../../environments/environment';
import { AvatarModule } from '@openng/optimus-ui/avatar';
import { ResolveApiUrlPipe } from '../../../shared/pipes/resolve-api-url.pipe';
import { UrlService } from '../../../core/services/url.service';
import { ProcessedContentPipe } from '../../../shared/pipes/processed-content.pipe';
import { UserProfileDrawerService } from '../../../core/services/user-profile-drawer.service';
import { ReactionListComponent } from '../../../shared/components/reaction-list/reaction-list.component';
import { FriendlyDatePipe } from '../../../shared/pipes/friendly-date.pipe';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { EventBringListComponent } from './event-bring-list.component';
import { EventPhotosComponent } from './event-photos.component';

@Component({
  selector: 'app-event-detail',
  standalone: true,
  imports: [
    FriendlyDatePipe,
    CommonModule,
    RouterModule,
    ButtonModule,
    CardModule,
    TagModule,
    DividerModule,
    ProgressSpinnerModule,
    AvatarModule,
    ResolveApiUrlPipe,
    ProcessedContentPipe,
    ReactionListComponent,
    DialogModule,
    MenuModule,
    InputTextModule,
    EventBringListComponent,
    EventPhotosComponent,
  ],
  template: `
    <div class="max-w-4xl mx-auto">
      <p-dialog
        [visible]="imageDialogVisible()"
        [modal]="true"
        [dismissableMask]="true"
        [draggable]="false"
        [resizable]="false"
        [showHeader]="true"
        [header]="'Afbeelding wijzigen'"
        [style]="{ width: 'min(92vw, 560px)' }"
        [breakpoints]="{ '768px': '90vw' }"
        (onHide)="closeImageModal()"
      >
        <div class="flex flex-col gap-4">
          <div
            class="flex justify-center rounded-2xl border border-surface-200 dark:border-surface-700 bg-surface-100 dark:bg-surface-800 p-3 min-h-56"
          >
            @if (imagePreview()) {
              <img
                [src]="imagePreview()"
                alt="Preview van eventafbeelding"
                class="max-h-64 w-full rounded-xl object-cover shadow-sm"
              />
            } @else if (event()?.imageUrl) {
              <img
                [src]="$safeNavigationMigration(event()?.imageUrl) | resolveApiUrl"
                alt="Huidige eventafbeelding"
                class="max-h-64 w-full rounded-xl object-cover shadow-sm"
              />
            } @else {
              <div
                class="flex min-h-56 w-full items-center justify-center rounded-xl border border-dashed border-surface-300 dark:border-surface-600 text-sm text-surface-500"
              >
                Geen afbeelding beschikbaar
              </div>
            }
          </div>

          <div class="flex items-center justify-center">
            <label
              class="inline-flex cursor-pointer items-center gap-2 rounded-full border border-primary-500 bg-primary-500/10 px-4 py-2 text-sm font-medium text-primary-700 dark:text-primary-300 transition hover:bg-primary-500/20"
            >
              <i class="pi pi-upload"></i>
              Kies afbeelding
              <input
                #eventImageInput
                type="file"
                accept="image/png, image/jpeg, image/webp"
                class="hidden"
                (change)="onImageFileSelected($event)"
              />
            </label>
          </div>

          @if (selectedImageFile()) {
            <div
              class="rounded-lg border border-surface-200 bg-surface-50 px-3 py-2 text-xs text-surface-600 dark:border-surface-700 dark:bg-surface-900 dark:text-surface-300"
            >
              {{ selectedImageFile()?.name }}
            </div>
          }

          <div class="flex justify-end gap-2 pt-2">
            <p-button
              label="Annuleren"
              severity="secondary"
              [outlined]="true"
              (onClick)="closeImageModal()"
            />
            <p-button
              label="Opslaan"
              icon="pi pi-check"
              [disabled]="!selectedImageFile() || uploadingImage()"
              [loading]="uploadingImage()"
              (onClick)="uploadSelectedImage()"
            />
          </div>
        </div>
      </p-dialog>

      @if (loading()) {
        <div class="flex justify-center items-center p-12">
          <p-progress-spinner ariaLabel="loading"></p-progress-spinner>
        </div>
      } @else if (event()) {
        <div class="flex flex-col gap-6">
          <div class="flex justify-between items-center gap-3">
            <div class="flex items-center gap-3 min-w-0">
              <p-button
                icon="pi pi-arrow-left"
                [text]="true"
                severity="secondary"
                routerLink="/events"
              />
              <h1 class="text-3xl font-bold m-0 text-surface-900 dark:text-surface-0 break-words min-w-0">
                {{ event()?.title }}
              </h1>
            </div>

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
          </div>

          <div class="grid grid-cols-12 gap-6">
            <div class="col-span-12 lg:col-span-8 flex flex-col gap-6">
              <p-card class="overflow-hidden">
                <ng-template #header>
                  @if (event()?.imageUrl) {
                    <img
                      [src]="$safeNavigationMigration(event()?.imageUrl) | resolveApiUrl"
                      [alt]="event()?.title ?? ''"
                      class="w-full h-64 object-cover"
                    />
                  }
                </ng-template>

                <div class="flex flex-col gap-4">
                  <div class="grid grid-cols-2 gap-4">
                    <div class="flex flex-col gap-1">
                      <span class="text-xs text-surface-500 uppercase font-bold tracking-wider">{{
                        ls.t().start_date
                      }}</span>
                      <div class="flex items-center gap-2">
                        <i class="pi pi-calendar text-primary-500"></i>
                        <span class="font-medium">{{
                          $safeNavigationMigration(event()?.startDateTime)
                            | date: 'EEEE d MMMM yyyy, HH:mm'
                        }}</span>
                      </div>
                    </div>
                    <div class="flex flex-col gap-1">
                      <span class="text-xs text-surface-500 uppercase font-bold tracking-wider">{{
                        ls.t().end_date
                      }}</span>
                      <div class="flex items-center gap-2">
                        <i class="pi pi-calendar text-primary-500"></i>
                        <span class="font-medium">{{
                          $safeNavigationMigration(event()?.endDateTime)
                            | date: 'EEEE d MMMM yyyy, HH:mm'
                        }}</span>
                      </div>
                    </div>
                  </div>

                  @if (event()?.locationName) {
                    <p-divider></p-divider>
                    <div class="flex flex-col gap-2">
                      <span class="text-xs text-surface-500 uppercase font-bold tracking-wider"
                        >{{ ls.t().event_location_label }}</span
                      >
                      <div class="flex items-center gap-2 mb-2">
                        <i class="pi pi-map-marker text-primary-500"></i>
                        <span class="font-medium">{{ event()?.locationName }}</span>
                      </div>
                      @if (event()?.latitude && event()?.longitude) {
                        <a
                          [href]="
                            'https://www.google.com/maps/search/?api=1&query=' +
                            $safeNavigationMigration(event()?.latitude) +
                            ',' +
                            $safeNavigationMigration(event()?.longitude)
                          "
                          target="_blank"
                          class="relative w-full h-48 block rounded-lg overflow-hidden border border-surface-200 dark:border-surface-700 shadow-sm transition-all hover:shadow-md hover:border-primary-500 cursor-pointer group"
                        >
                          <div
                            #detailMapContainer
                            class="w-full h-full z-0 pointer-events-none grayscale-[0.2] transition-all group-hover:grayscale-0 group-hover:scale-105"
                          ></div>
                          <div
                            class="absolute inset-0 bg-black/5 group-hover:bg-transparent transition-colors pointer-events-none"
                          ></div>
                          <div class="absolute top-3 left-3 pointer-events-none">
                            <span
                              class="text-white text-[10px] sm:text-xs font-bold bg-black/50 px-2 py-1 rounded-md backdrop-blur-md flex items-center gap-1 border border-white/10 group-hover:bg-primary-500/80 transition-all shadow-lg"
                            >
                              <i class="pi pi-external-link"></i>
                              Ga naar Google Maps
                            </span>
                          </div>
                        </a>
                      }
                      @if (directionsUrl(); as url) {
                        <a
                          [href]="url"
                          target="_blank"
                          rel="noopener noreferrer"
                          class="self-start mt-1 inline-flex items-center gap-2 text-sm font-medium text-primary-600 dark:text-primary-400 hover:underline"
                        >
                          <i class="pi pi-directions" aria-hidden="true"></i>
                          Route plannen
                        </a>
                      }
                    </div>
                  }

                  <p-divider></p-divider>

                  @if (event()?.requiredRoles && event()!.requiredRoles!.length > 0) {
                    <div class="flex flex-col gap-2 mb-4">
                      <span class="text-xs text-surface-500 uppercase font-bold tracking-wider"
                        >Toegestane Rollen</span
                      >
                      <div class="flex gap-2 flex-wrap">
                        @for (role of event()?.requiredRoles; track role) {
                          <p-tag severity="secondary" [value]="role" icon="pi pi-lock"></p-tag>
                        }
                      </div>
                    </div>
                  }

                  <div
                    class="rich-text-content prose dark:prose-invert max-w-none"
                    style="word-wrap: break-word; overflow-wrap: break-word; word-break: normal; white-space: normal;"
                    [innerHTML]="$safeNavigationMigration(event()?.description) | processedContent"
                  ></div>
                </div>
              </p-card>

              <!-- RSVP Section -->
              <p-card
                class="bg-primary-50/50 dark:bg-primary-900/10 border-primary-100 dark:border-primary-900/20"
              >
                <div class="flex flex-col gap-5 p-2">
                  <div class="flex flex-col gap-2">
                    <h3 id="rsvp-title" class="text-xl font-bold m-0 text-surface-900 dark:text-surface-0">
                      Ben je erbij?
                    </h3>
                    <p class="text-surface-600 dark:text-surface-400 m-0">
                      Laat weten of je komt zodat we rekening kunnen houden met de planning.
                    </p>
                    @if (event()?.maxAttendees; as max) {
                      <p class="m-0 text-sm font-medium text-surface-700 dark:text-surface-200">
                        <i class="pi pi-users mr-1" aria-hidden="true"></i>
                        {{ ls.translate('spots_taken', { taken: event()?.acceptedUsers?.length ?? 0, max: max }) }}
                        @if (event()?.isFull) {
                          <p-tag severity="warn" [value]="ls.t().event_full" class="ml-2"></p-tag>
                        }
                      </p>
                    }
                    @if (event()?.responseDeadline; as deadline) {
                      <p class="m-0 text-sm font-medium text-surface-700 dark:text-surface-200">
                        <i class="pi pi-clock mr-1" aria-hidden="true"></i>
                        @if (event()?.responsesClosed) {
                          {{ ls.t().responses_closed }}
                        } @else {
                          {{ ls.translate('respond_before', { date: (deadline | date: 'EEEE d MMMM, HH:mm') ?? '' }) }}
                        }
                      </p>
                    }
                  </div>

                  <div class="flex flex-col gap-3 items-stretch">
                    @if (authService.isAuthenticated()) {
                      @if (canRsvp()) {
                        <div class="answer-buttons grid grid-cols-3 gap-2 sm:flex sm:flex-wrap" role="group" aria-labelledby="rsvp-title">
                          <p-button
                            [label]="ls.t().accept"
                            icon="pi pi-check"
                            [severity]="myAnswer() === 'yes' ? 'success' : 'secondary'"
                            [outlined]="myAnswer() !== 'yes'"
                            [ariaPressed]="myAnswer() === 'yes'"
                            (onClick)="answer('yes')"
                            [fluid]="true"
                            class="min-w-0"
                            [loading]="rsvpLoading()"
                            [disabled]="!canAccept()"
                          />
                          <p-button
                            [label]="ls.t().answer_maybe"
                            icon="pi pi-question"
                            [severity]="myAnswer() === 'maybe' ? 'warn' : 'secondary'"
                            [outlined]="myAnswer() !== 'maybe'"
                            [ariaPressed]="myAnswer() === 'maybe'"
                            (onClick)="answer('maybe')"
                            [fluid]="true"
                            class="min-w-0"
                            [loading]="rsvpLoading()"
                            [disabled]="event()?.responsesClosed === true"
                          />
                          <p-button
                            [label]="ls.t().decline"
                            icon="pi pi-times"
                            [severity]="myAnswer() === 'no' ? 'danger' : 'secondary'"
                            [outlined]="myAnswer() !== 'no'"
                            [ariaPressed]="myAnswer() === 'no'"
                            (onClick)="answer('no')"
                            [fluid]="true"
                            class="min-w-0"
                            [loading]="rsvpLoading()"
                            [disabled]="event()?.responsesClosed === true"
                          />
                        </div>
                        <div class="flex flex-col gap-1 w-full md:max-w-md">
                          <label for="answer-note" class="text-sm font-medium text-surface-700 dark:text-surface-200">{{ ls.t().answer_note_label }}</label>
                          <div class="flex gap-2">
                            <input pInputText id="answer-note" class="flex-1 min-w-0" maxlength="140"
                              [placeholder]="ls.t().answer_note_placeholder" [value]="note()"
                              [disabled]="event()?.responsesClosed === true"
                              (input)="note.set($any($event.target).value)" />
                            @if (myAnswer() && noteChanged()) {
                              <p-button icon="pi pi-save" [ariaLabel]="ls.t().answer_note_save" [outlined]="true"
                                [loading]="rsvpLoading()" (onClick)="answer(myAnswer()!, true)" />
                            }
                          </div>
                        </div>
                      } @else {
                        <div
                          class="flex items-center gap-2 text-surface-500 bg-surface-100 dark:bg-surface-800 p-2 rounded-lg"
                        >
                          <i class="pi pi-lock"></i>
                          <span class="text-sm font-medium"
                            >Je hebt niet de juiste rol om je aan te melden.</span
                          >
                        </div>
                      }
                    } @else {
                      <p-button
                        [label]="ls.t().login"
                        icon="pi pi-sign-in"
                        [routerLink]="['/login']"
                        [queryParams]="{ returnUrl: router.url }"
                      />
                    }
                  </div>
                </div>
              </p-card>

              @if (authService.isAuthenticated() && canRsvp()) {
                <app-event-bring-list [eventId]="event()!.id" [canAct]="isMember()" />
                <app-event-photos [eventId]="event()!.id" [eventTitle]="event()!.title" />
              }

              <p-card [header]="ls.t().event_answers_header">
                <app-reaction-list
                  [targetId]="event()!.id"
                  [targetType]="'Event'"
                ></app-reaction-list>
              </p-card>
            </div>

            <div class="col-span-12 lg:col-span-4 flex flex-col gap-6">
              <p-card [header]="ls.t().attendees">
                <div class="flex flex-col gap-4">
                  <div class="flex justify-between items-center">
                    <span class="text-surface-600">{{ ls.t().accept }}</span>
                    <p-tag
                      severity="success"
                      [value]="$safeNavigationMigration(event()?.acceptedUsers?.length?.toString())"
                    ></p-tag>
                  </div>
                  <div class="flex flex-col gap-2 mb-2 px-2">
                    <!-- A preview of the list below, which has the focusable names. -->
                    <div class="flex -space-x-2" aria-hidden="true">
                      @for (user of event()?.acceptedUsers?.slice(0, 5); track user.userId) {
                        <p-avatar
                          [image]="(user.profilePictureUrl | resolveApiUrl) || undefined"
                          [label]="
                            !user.profilePictureUrl ? user.userName.substring(0, 1) : undefined
                          "
                          shape="circle"
                          size="normal"
                          class="ring-2 ring-surface-0 dark:ring-surface-900 shadow-sm cursor-pointer"
                          [title]="user.userName"
                          (click)="$event.stopPropagation(); drawerService.open(user.userId)"
                        ></p-avatar>
                      }
                      @if ((event()?.acceptedUsers?.length ?? 0) > 5) {
                        <div
                          class="flex h-8 w-8 rounded-full ring-2 ring-surface-0 dark:ring-surface-900 bg-surface-200 dark:bg-surface-700 items-center justify-center text-xs font-bold text-surface-600 dark:text-surface-300 shadow-sm"
                        >
                          +{{ (event()?.acceptedUsers?.length ?? 0) - 5 }}
                        </div>
                      }
                    </div>
                  </div>
                  <div class="flex flex-col gap-2 max-h-48 overflow-y-auto pr-2 custom-scrollbar">
                    @for (user of event()?.acceptedUsers; track user.userId) {
                      <div
                        class="flex items-center gap-2 p-2 bg-surface-50 dark:bg-surface-800 rounded-lg"
                      >
                        <span class="flex flex-col min-w-0">
                          <button type="button" class="member-link text-sm font-medium" (click)="drawerService.open(user.userId)">
                            <p-avatar
                          [image]="(user.profilePictureUrl | resolveApiUrl) || undefined"
                          [label]="
                            !user.profilePictureUrl ? user.userName.substring(0, 1) : undefined
                          "
                          shape="circle"
                          size="normal"
                              aria-hidden="true"
                            ></p-avatar>
                            <span class="min-w-0 truncate">{{ user.userName }}</span>
                          </button>
                          @if (user.note) {
                            <span class="text-xs text-surface-500 break-words">{{ user.note }}</span>
                          }
                        </span>
                      </div>
                    } @empty {
                      <span class="text-xs text-surface-400 italic">{{ ls.t().answers_yes_empty }}</span>
                    }
                  </div>

                  <p-divider></p-divider>

                  <div class="flex justify-between items-center">
                    <span class="text-surface-600">{{ ls.t().answer_maybe }}</span>
                    <p-tag severity="warn" [value]="(event()?.maybeUsers?.length ?? 0).toString()"></p-tag>
                  </div>
                  <div class="flex flex-col gap-2 max-h-48 overflow-y-auto pr-2 custom-scrollbar">
                    @for (user of event()?.maybeUsers ?? []; track user.userId) {
                      <div class="flex items-center gap-2 p-2 bg-surface-50 dark:bg-surface-800 rounded-lg">
                        <span class="flex flex-col min-w-0">
                          <button type="button" class="member-link text-sm" (click)="drawerService.open(user.userId)">
                            <p-avatar
                          [image]="(user.profilePictureUrl | resolveApiUrl) || undefined"
                          [label]="!user.profilePictureUrl ? user.userName.substring(0, 1) : undefined"
                          shape="circle"
                          size="normal"
                              aria-hidden="true"
                            ></p-avatar>
                            <span class="min-w-0 truncate">{{ user.userName }}</span>
                          </button>
                          @if (user.note) {
                            <span class="text-xs text-surface-500 break-words">{{ user.note }}</span>
                          }
                        </span>
                      </div>
                    } @empty {
                      <span class="text-xs text-surface-400 italic">{{ ls.t().answers_maybe_empty }}</span>
                    }
                  </div>

                  <p-divider></p-divider>

                  <div class="flex justify-between items-center">
                    <span class="text-surface-600">{{ ls.t().declined }}</span>
                    <p-tag
                      severity="danger"
                      [value]="$safeNavigationMigration(event()?.declinedUsers?.length?.toString())"
                    ></p-tag>
                  </div>
                  <div class="flex flex-col gap-2 max-h-48 overflow-y-auto pr-2 custom-scrollbar">
                    @for (user of event()?.declinedUsers; track user.userId) {
                      <div
                        class="flex items-center gap-2 p-2 bg-surface-50 dark:bg-surface-800 rounded-lg opacity-60"
                      >
                        <span class="flex flex-col min-w-0">
                          <button type="button" class="member-link text-sm" (click)="drawerService.open(user.userId)">
                            <p-avatar
                          [image]="(user.profilePictureUrl | resolveApiUrl) || undefined"
                          [label]="
                            !user.profilePictureUrl ? user.userName.substring(0, 1) : undefined
                          "
                          shape="circle"
                          size="normal"
                              aria-hidden="true"
                            ></p-avatar>
                            <span class="min-w-0 truncate">{{ user.userName }}</span>
                          </button>
                          @if (user.note) {
                            <span class="text-xs text-surface-500 break-words">{{ user.note }}</span>
                          }
                        </span>
                      </div>
                    } @empty {
                      <span class="text-xs text-surface-400 italic">{{ ls.t().answers_no_empty }}</span>
                    }
                  </div>
                </div>
              </p-card>

              <p-card [header]="ls.t().event_info_header">
                <div class="flex flex-col gap-3 text-sm">
                  <div class="flex justify-between items-start gap-4">
                    <span class="text-surface-500">{{ ls.t().organisers }}</span>
                    <ul class="flex flex-col items-end gap-2 m-0 p-0 list-none">
                      @for (organiser of organisers(); track organiser.userId) {
                        <li class="flex items-center gap-2">
                          <p-avatar
                            [image]="(organiser.profilePictureUrl | resolveApiUrl) || undefined"
                            [label]="
                              !organiser.profilePictureUrl
                                ? organiser.userName.substring(0, 1)
                                : undefined
                            "
                            shape="circle"
                            size="normal"
                            class="w-6 h-6 text-[10px] cursor-pointer"
                            aria-hidden="true"
                            (click)="drawerService.open(organiser.userId)"
                          ></p-avatar>
                          <button
                            type="button"
                            class="font-medium cursor-pointer hover:underline bg-transparent border-0 p-0 text-inherit"
                            (click)="drawerService.open(organiser.userId)"
                          >
                            {{ organiser.userName }}
                          </button>
                        </li>
                      }
                    </ul>
                  </div>
                  <div class="flex justify-between">
                    <span class="text-surface-500">{{ ls.t().event_created_on }}</span>
                    <span class="font-medium">{{
                      $safeNavigationMigration(event()?.createdOn) | friendlyDate
                    }}</span>
                  </div>
                </div>
              </p-card>
            </div>
          </div>
        </div>
      }
    </div>
  `,
  styles: [
    `
      .custom-scrollbar {
        scrollbar-width: thin;
        scrollbar-color: var(--p-surface-300) transparent;
      }
      @media (max-width: 639.98px) {
        :host ::ng-deep .answer-buttons .p-button {
          padding-inline: 0.5rem;
        }
        :host ::ng-deep .answer-buttons .p-button-icon {
          display: none;
        }
      }
      :host ::ng-deep .rich-text-content * {
        word-break: normal !important;
        overflow-wrap: break-word !important;
        white-space: normal !important;
      }
      :host ::ng-deep .rich-text-content ul,
      :host ::ng-deep .rich-text-content ol {
        margin-bottom: 1rem;
        padding-left: 1.5rem;
      }
      :host ::ng-deep .rich-text-content ul {
        list-style-type: disc;
      }
      :host ::ng-deep .rich-text-content ol {
        list-style-type: decimal;
      }
      :host ::ng-deep .rich-text-content li {
        margin-bottom: 0.5rem;
      }
    `,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class EventDetailComponent implements OnInit {
  readonly eventService = inject(EventService);
  public readonly authService = inject(AuthService);
  private readonly activatedRoute = inject(ActivatedRoute);
  public readonly router = inject(Router);
  private readonly messageService = inject(MessageService);
  private readonly confirmation = inject(ConfirmationService);
  private readonly titleService = inject(Title);
  private readonly document = inject(DOCUMENT);
  private readonly urlService = inject(UrlService);
  ls = inject(LanguageService);
  private readonly googleMapsService = inject(GoogleMapsService);
  private readonly themeService = inject(ThemeService);
  drawerService = inject(UserProfileDrawerService);

  detailMapContainer = viewChild<ElementRef>('detailMapContainer');
  private readonly eventImageInput = viewChild<ElementRef<HTMLInputElement>>('eventImageInput');
  private map?: google.maps.Map;
  private mapInitialized = false;
  apiLoaded = signal<boolean>(false);
  imageDialogVisible = signal(false);
  imagePreview = signal<string | null>(null);
  selectedImageFile = signal<File | null>(null);
  uploadingImage = signal(false);

  constructor() {
    // Handle map initialization and theme updates
    effect(() => {
      const container = this.detailMapContainer()?.nativeElement;
      const evt = this.event();
      const apiLoaded = this.apiLoaded();
      const lat = this.sanitizeCoordinate(evt?.latitude);
      const lng = this.sanitizeCoordinate(evt?.longitude);

      if (apiLoaded && container && lat && lng) {
        // If theme changed, we need to re-initialize because colorScheme is init-only
        this.initDetailMap(lat, lng, evt?.locationName || '');
      }
    });
  }

  event = signal<EventDto | null>(null);
  loading = signal<boolean>(false);
  rsvpLoading = signal<boolean>(false);

  canEdit = computed(() => {
    const user = this.authService.currentUser();
    const currentEvent = this.event();
    if (!user || !currentEvent) return false;

    return user.roles.includes('Admin') || isEventOrganiser(currentEvent, user.id);
  });

  /** Google Maps directions to the event: to its coordinates, or else to its location's name. */
  directionsUrl = computed(() => {
    const evt = this.event();
    if (!evt?.locationName) return null;
    const lat = this.sanitizeCoordinate(evt.latitude);
    const lng = this.sanitizeCoordinate(evt.longitude);
    const destination = lat !== undefined && lng !== undefined ? `${lat},${lng}` : evt.locationName;
    return `https://www.google.com/maps/dir/?api=1&destination=${encodeURIComponent(destination)}`;
  });

  /** Co-organisers can edit, but only the creator and admins can delete. */
  canDelete = computed(() => {
    const user = this.authService.currentUser();
    const currentEvent = this.event();
    if (!user || !currentEvent) return false;

    return user.roles.includes('Admin') || user.id === currentEvent.creatorId;
  });

  /** The actions under the "..." button next to the title. */
  actionItems = computed<MenuItem[]>(() => {
    const e = this.event();
    if (!e) return [];
    const t = this.ls.t();
    const items: MenuItem[] = [
      { label: t.share, icon: 'pi pi-share-alt', command: () => this.share() },
      { label: t.add_to_calendar, icon: 'pi pi-calendar-plus', command: () => this.downloadCalendar(e.id) },
    ];
    if (this.canEdit()) {
      items.push(
        { label: t.edit, icon: 'pi pi-pencil', routerLink: ['/events', e.id, 'edit'] },
        { label: t.event_change_image, icon: 'pi pi-image', command: () => this.triggerImageUpload() },
      );
    }
    if (this.canDelete()) {
      items.push(
        { separator: true },
        { label: t.delete, icon: 'pi pi-trash', styleClass: 'menu-item-danger', command: () => this.deleteEvent() },
      );
    }
    return items;
  });

  organisers = computed(() => {
    const currentEvent = this.event();
    return currentEvent ? eventOrganisers(currentEvent) : [];
  });

  canRsvp = computed(() => {
    const user = this.authService.currentUser();
    const evt = this.event();
    if (!user || !evt) return false;

    if (user.roles.includes('Admin')) return true;
    if (!evt.requiredRoles || evt.requiredRoles.length === 0) return true;

    return evt.requiredRoles.some((role) => user.roles.includes(role));
  });

  /** The user's answer: from userAnswer, or for an older API from the v1 response. */
  myAnswer = computed<EventAnswer | null>(() => {
    const evt = this.event();
    if (!evt) return null;
    if (evt.userAnswer) return evt.userAnswer;
    if (evt.userResponse === EventResponseStatus.Accepted) return 'yes';
    if (evt.userResponse === EventResponseStatus.Declined) return 'no';
    return null;
  });

  /** The note being typed; filled from the event when it loads. */
  note = signal('');
  noteChanged = computed(() => this.note().trim() !== (this.event()?.userNote ?? ''));

  /** Members and admins claim bring-list items (kiosk and review accounts only read). */
  isMember = computed(() => {
    const roles = this.authService.currentUser()?.roles ?? [];
    return roles.includes('User') || roles.includes('Admin');
  });

  /** Accepting is closed after the deadline and when full, unless you already accepted. */
  canAccept = computed(() => {
    const evt = this.event();
    if (!evt || evt.responsesClosed) return false;
    return !evt.isFull || this.myAnswer() === 'yes';
  });

  ngOnInit(): void {
    const id = this.activatedRoute.snapshot.paramMap.get('id');
    if (id) {
      this.loadEvent(id);
    }

    this.googleMapsService
      .load()
      .pipe(take(1))
      .subscribe((loaded) => {
        this.apiLoaded.set(loaded);
      });
  }

  loadEvent(id: string): void {
    this.loading.set(true);
    this.eventService.getEvent(id).subscribe({
      next: (event) => {
        this.event.set(event);
        this.note.set(event?.userNote ?? '');
        this.loading.set(false);
        this.updateMetaTags(event);
      },
      error: () => {
        this.loading.set(false);
        this.messageService.add({
          severity: 'error',
          summary: 'Fout',
          detail: 'Kan evenement niet laden',
        });
      },
    });
  }

  private initDetailMap(lat: number, lng: number, name: string) {
    const container = this.detailMapContainer()?.nativeElement;
    if (!container) return;

    // Reset previous map state if re-initializing for a theme change
    if (this.map) {
      container.innerHTML = ''; // Clear container
    }

    this.mapInitialized = true;
    const isDark = this.themeService.isDark();

    this.googleMapsService
      .getMapId()
      .pipe(take(1))
      .subscribe((mapId) => {
        // Brief delay to ensure container is fully rendered
        setTimeout(async () => {
          const mapOptions: any = {
            center: { lat, lng },
            zoom: 15,
            mapId: mapId,
            colorScheme: isDark
              ? (google.maps as any).ColorScheme.DARK
              : (google.maps as any).ColorScheme.LIGHT,
            zoomControl: false,
            mapTypeControl: false,
            streetViewControl: false,
            fullscreenControl: false,
            gestureHandling: 'none', // Make it "static looking"
          };

          // Only apply inline styles if no Map ID is provided, to avoid API warnings
          if (!mapId) {
            mapOptions.styles = [
              { featureType: 'poi', elementType: 'labels', stylers: [{ visibility: 'off' }] },
            ];
          }

          this.map = new google.maps.Map(container, mapOptions);

          const markerLib = (await google.maps.importLibrary('marker')) as any;
          const AdvancedMarkerElement = markerLib.AdvancedMarkerElement;

          const marker = new AdvancedMarkerElement({
            position: { lat, lng },
            map: this.map,
            title: name,
          });
          void marker;
        }, 100);
      });
  }

  updateMetaTags(event: EventDto): void {
    // Only the tab title: link-preview crawlers don't run the SPA, so the Open Graph tags for an event come from
    // its share link (shareUrl), which the API serves with them.
    this.titleService.setTitle(`${event.title} - SSSKL`);
  }

  /**
   * The event's share link: the API's page with the event's link preview (title, date, place, image) for
   * WhatsApp and the like. It sends people on to this page, and the app opens it as one of its links.
   */
  shareUrl(event: EventDto): string {
    // /share goes to the API like /api does (Front Door, Caddy, the dev proxy)
    return new URL(`/share/events/${encodeURIComponent(event.id)}`, environment.apiUrl || this.document.baseURI).href;
  }

  /** Downloads the event as .ics, like a link with the download attribute. */
  downloadCalendar(id: string): void {
    const link = this.document.createElement('a');
    link.href = this.urlService.resolveApiUrl(this.eventService.calendarPath(id)) ?? '';
    link.download = '';
    link.click();
  }

  triggerImageUpload(): void {
    const imageUrl = this.event()?.imageUrl ?? null;
    const resolvedImageUrl = imageUrl ? (this.urlService.resolveApiUrl(imageUrl) ?? null) : null;

    this.imageDialogVisible.set(true);
    this.selectedImageFile.set(null);
    this.imagePreview.set(resolvedImageUrl);
  }

  closeImageModal(): void {
    const imageUrl = this.event()?.imageUrl ?? null;
    const resolvedImageUrl = imageUrl ? (this.urlService.resolveApiUrl(imageUrl) ?? null) : null;

    this.imageDialogVisible.set(false);
    this.selectedImageFile.set(null);
    this.imagePreview.set(resolvedImageUrl);
    const input = this.eventImageInput();
    if (input) {
      input.nativeElement.value = '';
    }
  }

  onImageFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];

    if (!file) {
      const imageUrl = this.event()?.imageUrl ?? null;
      const resolvedImageUrl = imageUrl ? (this.urlService.resolveApiUrl(imageUrl) ?? null) : null;

      this.selectedImageFile.set(null);
      this.imagePreview.set(resolvedImageUrl);
      return;
    }

    // The server can't read HEIC/HEIF. With this accept list iOS hands over a JPEG, but a file picked another
    // way can still be HEIC: explain instead of failing on upload.
    if (isHeicFile(file)) {
      input.value = '';
      this.messageService.add({
        severity: 'warn',
        summary: this.ls.t().error,
        detail: this.ls.t().event_image_heic_unsupported,
      });
      return;
    }

    this.selectedImageFile.set(file);
    this.imagePreview.set(URL.createObjectURL(file));
  }

  uploadSelectedImage(): void {
    const file = this.selectedImageFile();
    const currentEvent = this.event();

    if (!file || !currentEvent) {
      return;
    }

    this.uploadingImage.set(true);
    this.eventService.updateEventImage(currentEvent.id, file).subscribe({
      next: () => {
        this.messageService.add({
          severity: 'success',
          summary: 'Succes',
          detail: 'Afbeelding bijgewerkt',
        });
        this.uploadingImage.set(false);
        this.closeImageModal();
        this.loadEvent(currentEvent.id);
      },
      error: (err: { status?: number; error?: unknown }) => {
        this.uploadingImage.set(false);
        // A 400 carries a Dutch reason (an unreadable or HEIC image).
        const reason = err?.status === 400 && typeof err.error === 'string' ? err.error : null;
        this.messageService.add({
          severity: 'error',
          summary: 'Fout',
          detail: reason ?? 'Afbeelding uploaden mislukt',
        });
      },
    });
  }

  share(): void {
    const currentEvent = this.event();
    if (!currentEvent) return;

    if (navigator.share) {
      navigator
        .share({
          title: currentEvent.title,
          text: 'Meld je nu aan voor ' + currentEvent.title + '!',
          url: this.shareUrl(currentEvent),
        })
        .catch((err) => console.error('Share failed', err));
    } else {
      // Fallback to clipboard
      navigator.clipboard
        .writeText(this.shareUrl(currentEvent))
        .then(() => {
          this.messageService.add({
            severity: 'success',
            summary: 'Gekopieerd',
            detail: 'Link gekopieerd naar klembord',
          });
        })
        .catch((err) => console.error('Copy to clipboard failed', err));
    }
  }

  /** Ja, Misschien or Nee, sent with the note; <paramref name="noteOnly"/>: only the note changed. */
  answer(answer: EventAnswer, noteOnly = false): void {
    const currentEvent = this.event();
    if (!currentEvent) return;

    this.rsvpLoading.set(true);
    const note = this.note().trim() || null;
    this.eventService.answer(currentEvent.id, answer, note).subscribe({
      next: (updated) => {
        this.rsvpLoading.set(false);
        if (updated) {
          this.event.set(updated);
          this.note.set(updated.userNote ?? '');
        } else {
          this.loadEvent(currentEvent.id);
        }
        const done = {
          yes: this.ls.t().answer_saved_yes,
          maybe: this.ls.t().answer_saved_maybe,
          no: this.ls.t().answer_saved_no,
        }[answer];
        this.messageService.add({
          severity: 'success',
          summary: 'Gedaan!',
          detail: noteOnly ? this.ls.t().answer_note_saved : done,
        });
      },
      error: (err: { status?: number }) => {
        this.rsvpLoading.set(false);
        if (err?.status === 409) {
          // Full or past the deadline since the page loaded: show the current state.
          this.loadEvent(currentEvent.id);
          this.messageService.add({ severity: 'warn', summary: 'Fout', detail: this.ls.t().rsvp_not_possible });
          return;
        }
        this.messageService.add({ severity: 'error', summary: 'Fout', detail: 'RSVP mislukt' });
      },
    });
  }

  deleteEvent(): void {
    const currentEvent = this.event();
    if (!currentEvent) return;

    this.confirmation.confirm({
      header: this.ls.t().confirm_delete_title,
      message: this.ls.t().confirm_delete_event,
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: this.ls.t().delete,
      rejectLabel: this.ls.t().cancel,
      acceptButtonStyleClass: 'p-button-danger',
      rejectButtonStyleClass: 'p-button-text p-button-secondary',
      accept: () =>
        this.eventService.deleteEvent(currentEvent.id).subscribe({
          next: () => {
            void this.router.navigate(['/events']);
          },
          error: () => {
            this.messageService.add({
              severity: 'error',
              summary: this.ls.t().error,
              detail: this.ls.t().event_delete_failed,
            });
          },
        }),
    });
  }

  private sanitizeCoordinate(coord: number | undefined): number | undefined {
    if (coord === undefined || coord === null || Number.isNaN(coord)) return undefined;
    if (coord === 0) return 0;

    // Standard coordinates are between -180 and 180
    if (Math.abs(coord) <= 180) return coord;

    // If coordinate is ridiculously large, it was likely mangled by locale issues (dot vs comma)
    let fixed = coord;
    while (Math.abs(fixed) > 180) {
      fixed /= 10;
    }

    return fixed;
  }
}

/** HEIC/HEIF photos (iPhone), which the server can't decode. */
export function isHeicFile(file: File): boolean {
  const type = file.type.toLowerCase();
  return type === 'image/heic' || type === 'image/heif' || /\.(heic|heif)$/i.test(file.name);
}
