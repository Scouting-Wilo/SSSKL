import { Component, ChangeDetectionStrategy, computed, inject, signal, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import {
  FormBuilder,
  FormGroup,
  FormsModule,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { Observable } from 'rxjs';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { EditorModule } from '@openng/optimus-ui/editor';
import { DatePickerModule } from '@openng/optimus-ui/datepicker';
import { InputNumberModule } from '@openng/optimus-ui/inputnumber';
import { SelectModule } from '@openng/optimus-ui/select';
import { EventRepeat, MAX_REPEAT_MONTHS, repeatStarts, toPlainDate } from './event-repeat';
import { friendlyDate } from '../../../shared/pipes/friendly-date.pipe';
import { EventPollService } from '../services/event-poll.service';
import { EventService } from '../services/event.service';
import { AuthService } from '../../../core/auth/auth.service';
import { LanguageService } from '../../../core/services/language.service';
import { MessageService } from '@openng/optimus-ui/api';
import { ProgressSpinnerModule } from '@openng/optimus-ui/progressspinner';
import { HasUnsavedChanges, warnBeforeUnload } from '../../../core/guards/unsaved-changes.guard';
import { FileUploadModule } from '@openng/optimus-ui/fileupload';
import { MultiSelect } from '@openng/optimus-ui/multiselect';
import { ResolveApiUrlPipe } from '../../../shared/pipes/resolve-api-url.pipe';
import { EmbeddedService } from '../../../core/services/embedded.service';
import { RoleService } from '../../admin/services/role.service';
import { Role } from '../../../core/models/role.model';
import { ApplicationUserDto } from '../../../core/models/application-user.model';
import { isEventOrganiser } from '../../../core/models/event.model';
import { ApplicationUserService } from '../../users/services/application-user.service';
import {
  LocationSelectorComponent,
  LocationResult,
} from '../../../shared/components/location-selector/location-selector.component';

@Component({
  selector: 'app-event-edit',
  standalone: true,
  imports: [
    CommonModule,
    RouterModule,
    FormsModule,
    ReactiveFormsModule,
    ButtonModule,
    CardModule,
    InputTextModule,
    EditorModule,
    DatePickerModule,
    InputNumberModule,
    SelectModule,
    ProgressSpinnerModule,
    FileUploadModule,
    MultiSelect,
    ResolveApiUrlPipe,
    LocationSelectorComponent,
  ],
  template: `
    <div class="max-w-3xl mx-auto">
      <div class="flex items-center gap-3 mb-6">
        <p-button
          icon="pi pi-arrow-left"
          [text]="true"
          severity="secondary"
          [routerLink]="isEdit ? ['/events', eventId] : ['/events']"
        />
        <h1 class="text-3xl font-bold m-0 text-surface-900 dark:text-surface-0">
          {{ isEdit ? ls.t().edit_event : ls.t().create_event }}
        </h1>
      </div>

      <p-card>
        <form [formGroup]="eventForm" class="flex flex-col gap-6">
          <div class="flex flex-col gap-2">
            <label for="title" class="font-bold">{{ ls.t().title }}</label>
            <input
              pInputText
              id="title"
              formControlName="title"
              [placeholder]="ls.t().title"
              class="w-full"
            />
            @if (eventForm.get('title')?.touched && eventForm.get('title')?.invalid) {
              <small class="text-red-500">Titel is verplicht</small>
            }
          </div>

          <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
            <div class="flex flex-col gap-2">
              <label for="startDateTime" class="font-bold">{{ ls.t().start_date }}</label>
              <p-datepicker
                id="startDateTime"
                formControlName="startDateTime"
                [showTime]="true"
                [showIcon]="true"
                appendTo="body"
                class="w-full"
              ></p-datepicker>
            </div>
            <div class="flex flex-col gap-2">
              <label for="endDateTime" class="font-bold">{{ ls.t().end_date }}</label>
              <p-datepicker
                id="endDateTime"
                formControlName="endDateTime"
                [minDate]="$safeNavigationMigration(eventForm.get('startDateTime')?.value)"
                [showTime]="true"
                [showIcon]="true"
                appendTo="body"
                class="w-full"
              ></p-datepicker>
            </div>
          </div>

          <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
            <div class="flex flex-col gap-2">
              <label for="responseDeadline" class="font-bold">{{ ls.t().response_deadline }}</label>
              <p-datepicker
                inputId="responseDeadline"
                formControlName="responseDeadline"
                [maxDate]="$safeNavigationMigration(eventForm.get('endDateTime')?.value)"
                [showTime]="true"
                [showIcon]="true"
                [showClear]="true"
                appendTo="body"
                class="w-full"
              ></p-datepicker>
              <small class="text-surface-500">{{ ls.t().response_deadline_hint }}</small>
            </div>
            <div class="flex flex-col gap-2">
              <label for="maxAttendees" class="font-bold">{{ ls.t().max_attendees }}</label>
              <p-input-number
                inputId="maxAttendees"
                formControlName="maxAttendees"
                [min]="1"
                [showButtons]="true"
                [useGrouping]="false"
                class="w-full"
              ></p-input-number>
              <small class="text-surface-500">{{ ls.t().max_attendees_hint }}</small>
            </div>
          </div>

          @if (!isEdit) {
            <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
              <div class="flex flex-col gap-2">
                <label for="repeat" class="font-bold">{{ ls.t().event_repeat }}</label>
                <p-select
                  inputId="repeat"
                  formControlName="repeat"
                  [options]="repeatOptions()"
                  optionLabel="label"
                  optionValue="value"
                  appendTo="body"
                  class="w-full"
                ></p-select>
              </div>
              @if (repeatValue() !== 'none') {
                <div class="flex flex-col gap-2">
                  <label for="repeatUntil" class="font-bold">{{ ls.t().event_repeat_until }}</label>
                  <p-datepicker
                    inputId="repeatUntil"
                    formControlName="repeatUntil"
                    [minDate]="repeatMinDate()"
                    [maxDate]="repeatMaxDate()"
                    [showIcon]="true"
                    dateFormat="dd-mm-yy"
                    appendTo="body"
                    class="w-full"
                  ></p-datepicker>
                  @if (eventForm.get('repeatUntil')?.touched && !eventForm.get('repeatUntil')?.value) {
                    <small class="text-red-500">{{ ls.t().event_repeat_until_required }}</small>
                  }
                </div>
              }
            </div>
            @if (repeatPreview(); as preview) {
              <p class="m-0 -mt-3 text-sm text-surface-600 dark:text-surface-300" aria-live="polite">
                <i class="pi pi-replay mr-1" aria-hidden="true"></i>{{ preview }}
                <span class="block text-surface-500">{{ ls.t().event_repeat_hint }}</span>
              </p>
            }
          }

          <div class="flex flex-col gap-2">
            <label for="requiredRoles" class="font-bold">Toegestane Rollen</label>
            <p-multiselect
              id="requiredRoles"
              formControlName="requiredRoles"
              [options]="availableRoles()"
              optionLabel="name"
              optionValue="name"
              [placeholder]="'Selecteer rollen'"
              display="chip"
              class="w-full"
            >
            </p-multiselect>
            <small class="text-surface-500"
              >Laat leeg om het evenement voor iedereen toegankelijk te maken.</small
            >
          </div>

          <div class="flex flex-col gap-2">
            <label for="organiserIds" class="font-bold">{{ ls.t().organisers }}</label>
            <p-multiselect
              inputId="organiserIds"
              formControlName="organiserIds"
              [options]="organiserOptions()"
              optionLabel="fullName"
              optionValue="id"
              [filter]="true"
              filterBy="fullName,userName"
              [placeholder]="ls.t().select_organisers"
              display="chip"
              appendTo="body"
              class="w-full"
            >
            </p-multiselect>
            <small class="text-surface-500">{{ ls.t().organisers_hint }}</small>
          </div>

          <div class="flex flex-col gap-2">
            <label class="font-bold">Afbeelding</label>
            @if (isEdit && currentImageUri()) {
              <div class="mb-2">
                <span class="text-sm text-surface-500 block mb-1">Huidige afbeelding:</span>
                <img
                  [src]="currentImageUri() | resolveApiUrl"
                  class="w-16 h-16 object-contain rounded-md border border-surface-200 dark:border-surface-700 bg-surface-100 dark:bg-surface-800"
                />
              </div>
            }
            <small class="text-surface-500"
              >De afbeelding kan je vanaf de eventpagina uploaden.</small
            >
          </div>

          <div class="flex flex-col gap-2">
            <label class="font-bold">{{ ls.t().description }}</label>
            <p-editor formControlName="description" [style]="{ height: '320px' }">
              <ng-template #header>
                <span class="ql-formats">
                  <button type="button" class="ql-bold" [attr.aria-label]="ls.t().editor_bold"></button>
                  <button type="button" class="ql-italic" [attr.aria-label]="ls.t().editor_italic"></button>
                  <button type="button" class="ql-underline" [attr.aria-label]="ls.t().editor_underline"></button>
                </span>
                <span class="ql-formats">
                  <button
                    type="button"
                    class="ql-list"
                    value="ordered"
                    [attr.aria-label]="ls.t().editor_ordered_list"
                  ></button>
                  <button
                    type="button"
                    class="ql-list"
                    value="bullet"
                    [attr.aria-label]="ls.t().editor_bullet_list"
                  ></button>
                </span>
                <span class="ql-formats">
                  <button type="button" class="ql-link" [attr.aria-label]="ls.t().editor_link"></button>
                </span>
              </ng-template>
            </p-editor>
          </div>

          <div class="flex flex-col gap-2">
            <label class="font-bold">Locatie</label>
            <app-location-selector
              [initialName]="$safeNavigationMigration(eventForm.get('locationName')?.value)"
              [initialLatitude]="$safeNavigationMigration(eventForm.get('latitude')?.value)"
              [initialLongitude]="$safeNavigationMigration(eventForm.get('longitude')?.value)"
              (locationChanged)="onLocationChanged($event)"
            ></app-location-selector>
          </div>

          <div class="flex justify-end gap-3 mt-4">
            <p-button
              [label]="ls.t().cancel"
              severity="secondary"
              [outlined]="true"
              [routerLink]="isEdit ? ['/events', eventId] : ['/events']"
            />
            <p-button
              [label]="ls.t().save"
              type="button"
              severity="primary"
              [loading]="submitting()"
              [disabled]="eventForm.invalid"
              (onClick)="onSubmit()"
            />
          </div>
        </form>
      </p-card>
    </div>
  `,
  styles: [],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:beforeunload)': 'onBeforeUnload($event)' },
})
export default class EventEditComponent implements OnInit, HasUnsavedChanges {
  private readonly fb = inject(FormBuilder);
  private readonly eventService = inject(EventService);
  private readonly authService = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly messageService = inject(MessageService);
  private readonly embedded = inject(EmbeddedService);
  ls = inject(LanguageService);

  eventForm: FormGroup;
  isEdit = false;
  eventId: string | null = null;
  submitting = signal<boolean>(false);
  currentImageUri = signal<string | null>(null);
  availableRoles = signal<Role[]>([]);
  availableUsers = signal<ApplicationUserDto[]>([]);
  /** The event's creator (the current user for a new event): always an organiser, so not a choice. */
  creatorId = signal<string | null>(null);
  organiserOptions = computed(() =>
    this.availableUsers().filter((u) => u.id !== this.creatorId()),
  );

  private readonly roleService = inject(RoleService);
  private readonly userService = inject(ApplicationUserService);
  private readonly pollService = inject(EventPollService);
  /** A new event planned from this closed date poll (events/new?pollId=): filled in from it, and linked to it. */
  pollId: string | null = null;

  readonly repeatOptions = computed(() => [
    { value: 'none', label: this.ls.t().event_repeat_none },
    { value: 'weekly', label: this.ls.t().event_repeat_weekly },
    { value: 'biweekly', label: this.ls.t().event_repeat_biweekly },
    { value: 'monthly', label: this.ls.t().event_repeat_monthly },
  ]);
  private readonly formValue = signal<Record<string, unknown>>({});
  readonly repeatValue = computed(() => (this.formValue()['repeat'] as EventRepeat | undefined) ?? 'none');
  private readonly startValue = computed(() => toDate(this.formValue()['startDateTime']));
  /** The day after the first event: a repeat ends on a later day. */
  readonly repeatMinDate = computed(() => {
    const start = this.startValue();
    return start ? new Date(start.getFullYear(), start.getMonth(), start.getDate() + 1) : null;
  });
  readonly repeatMaxDate = computed(() => {
    const start = this.startValue();
    return start ? new Date(start.getFullYear(), start.getMonth() + MAX_REPEAT_MONTHS, start.getDate()) : null;
  });
  /** "Maakt 8 losse evenementen, de laatste op …", or null while there is nothing to repeat. */
  readonly repeatPreview = computed(() => {
    const start = this.startValue();
    const until = toDate(this.formValue()['repeatUntil']);
    if (!start || !until || this.repeatValue() === 'none') return null;
    const starts = repeatStarts(start, this.repeatValue(), until);
    if (starts.length < 2) return null;
    return this.ls.translate('event_repeat_preview', {
      count: starts.length,
      last: friendlyDate(starts[starts.length - 1], 'day'),
    });
  });

  constructor() {
    this.eventForm = this.fb.group({
      title: ['', Validators.required],
      description: ['', Validators.required],
      startDateTime: [null, Validators.required],
      endDateTime: [null, Validators.required],
      responseDeadline: [null],
      maxAttendees: [null, Validators.min(1)],
      locationName: [null],
      latitude: [null],
      longitude: [null],
      requiredRoles: [[]],
      organiserIds: [[]],
      repeat: ['none' as EventRepeat],
      repeatUntil: [null as Date | null],
    });
    this.eventForm.valueChanges.subscribe((value) => this.formValue.set(value));
    this.eventForm.get('repeat')?.valueChanges.subscribe((repeat: EventRepeat) => {
      const until = this.eventForm.get('repeatUntil');
      until?.setValidators(repeat === 'none' ? null : Validators.required);
      until?.updateValueAndValidity();
    });

    this.eventForm.get('startDateTime')?.valueChanges.subscribe((startDateVal) => {
      if (!startDateVal) return;
      const startDate = startDateVal instanceof Date ? startDateVal : new Date(startDateVal);
      if (Number.isNaN(startDate.getTime())) return;

      const endDateVal = this.eventForm.get('endDateTime')?.value;
      if (!endDateVal) {
        const newEndDate = new Date(startDate.getTime() + 60 * 60 * 1000);
        this.eventForm.patchValue({ endDateTime: newEndDate }, { emitEvent: false });
        return;
      }

      const endDate = endDateVal instanceof Date ? endDateVal : new Date(endDateVal);
      if (Number.isNaN(endDate.getTime()) || endDate <= startDate) {
        const newEndDate = new Date(startDate.getTime() + 60 * 60 * 1000);
        this.eventForm.patchValue({ endDateTime: newEndDate }, { emitEvent: false });
      }
    });
  }

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (id) {
      this.eventId = id;
      this.isEdit = true;
      this.loadEvent(id);
    } else {
      this.creatorId.set(this.authService.currentUser()?.id ?? null);
      this.pollId = this.route.snapshot.queryParamMap.get('pollId');
      if (this.pollId) this.loadPoll(this.pollId);
    }
    this.loadRoles();
    this.loadUsers();
  }

  loadUsers(): void {
    this.userService.getUsers().subscribe({
      next: (res) =>
        this.availableUsers.set(
          [...res.items].sort((a, b) => a.fullName.localeCompare(b.fullName, 'nl')),
        ),
      error: () => console.error('Failed to load users'),
    });
  }

  loadRoles(): void {
    this.roleService.getAllRoles().subscribe({
      next: (roles) => this.availableRoles.set(roles),
      error: () => console.error('Failed to load roles'),
    });
  }

  loadEvent(id: string): void {
    this.eventService.getEvent(id).subscribe({
      next: (event) => {
        // Check permissions: admins can edit anything, users only events they organise
        const user = this.authService.currentUser();
        const isAdmin = user?.roles.includes('Admin');
        const isOrganiser = !!user && isEventOrganiser(event, user.id);

        if (!isAdmin && !isOrganiser) {
          this.messageService.add({
            severity: 'error',
            summary: 'Toegang geweigerd',
            detail: 'Je kunt alleen evenementen bewerken die je organiseert',
          });
          setTimeout(() => this.router.navigate(['/events']), 1500);
          return;
        }

        this.creatorId.set(event.creatorId);
        this.currentImageUri.set(event.imageUrl || null);
        this.eventForm.patchValue({
          title: event.title,
          description: event.description,
          startDateTime: new Date(event.startDateTime),
          endDateTime: new Date(event.endDateTime),
          responseDeadline: event.responseDeadline ? new Date(event.responseDeadline) : null,
          maxAttendees: event.maxAttendees ?? null,
          locationName: event.locationName,
          latitude: event.latitude,
          longitude: event.longitude,
          requiredRoles: event.requiredRoles || [],
          organiserIds: (event.organisers ?? [])
            .map((o) => o.userId)
            .filter((userId) => userId !== event.creatorId),
        });
      },
      error: () =>
        this.messageService.add({
          severity: 'error',
          summary: 'Fout',
          detail: 'Kan evenement niet laden',
        }),
    });
  }

  /** Title, description, roles and the chosen date (an hour long without an end) of the poll. */
  loadPoll(pollId: string): void {
    this.pollService.getPoll(pollId).subscribe({
      next: (poll) => {
        const option = poll.options.find((o) => o.id === poll.chosenOptionId);
        const start = option ? new Date(option.startDateTime) : null;
        this.eventForm.patchValue({
          title: poll.title,
          description: plainTextToHtml(poll.description),
          requiredRoles: poll.requiredRoles ?? [],
        });
        if (start) {
          const end = option?.endDateTime
            ? new Date(option.endDateTime)
            : new Date(start.getTime() + 60 * 60 * 1000);
          this.eventForm.patchValue({ startDateTime: start, endDateTime: end }, { emitEvent: false });
        }
      },
      error: () => {
        // The form still works; the event just isn't linked to the poll.
        this.pollId = null;
        this.messageService.add({ severity: 'error', summary: 'Fout', detail: this.ls.t().poll_load_failed });
      },
    });
  }

  onLocationChanged(location: LocationResult | null): void {
    // A programmatic patch doesn't mark the form dirty, but a chosen place is a change.
    this.eventForm.markAsDirty();
    if (location) {
      this.eventForm.patchValue({
        locationName: location.name,
        latitude: location.lat,
        longitude: location.lng,
      });
    } else {
      this.eventForm.patchValue({
        locationName: null,
        latitude: null,
        longitude: null,
      });
    }
  }

  hasUnsavedChanges(): boolean {
    return this.eventForm.dirty;
  }

  onBeforeUnload(event: BeforeUnloadEvent): void {
    warnBeforeUnload(event, this.hasUnsavedChanges());
  }

  onSubmit(): void {
    if (this.eventForm.invalid) return;

    this.submitting.set(true);
    const formValue = this.eventForm.value;

    const startIso =
      formValue.startDateTime instanceof Date
        ? formValue.startDateTime.toISOString()
        : new Date(formValue.startDateTime).toISOString();
    const endIso =
      formValue.endDateTime instanceof Date
        ? formValue.endDateTime.toISOString()
        : new Date(formValue.endDateTime).toISOString();

    const formData = new FormData();
    formData.append('Title', formValue.title);
    formData.append('Description', formValue.description);
    formData.append('StartDateTime', startIso);
    formData.append('EndDateTime', endIso);

    // Left out means "no deadline" and "no limit".
    if (formValue.responseDeadline) {
      formData.append('ResponseDeadline', new Date(formValue.responseDeadline).toISOString());
    }
    if (formValue.maxAttendees) formData.append('MaxAttendees', String(formValue.maxAttendees));

    if (formValue.locationName) formData.append('LocationName', formValue.locationName);
    if (formValue.latitude != null && formValue.longitude != null) {
      formData.append('Latitude', formValue.latitude.toString());
      formData.append('Longitude', formValue.longitude.toString());
    }

    if (formValue.requiredRoles && formValue.requiredRoles.length > 0) {
      formValue.requiredRoles.forEach((role: string, index: number) => {
        formData.append(`RequiredRoles[${index}]`, role);
      });
    }

    // Always send the creator too, so the list is never empty and removing every co-organiser still
    // reaches the API (an absent list keeps the organisers, for older clients).
    const organiserIds = [this.creatorId(), ...(formValue.organiserIds ?? [])].filter(
      (userId): userId is string => !!userId,
    );
    organiserIds.forEach((userId, index) => formData.append(`OrganiserIds[${index}]`, userId));

    if (!this.isEdit && this.pollId) formData.append('PollId', this.pollId);
    if (!this.isEdit && formValue.repeat && formValue.repeat !== 'none' && formValue.repeatUntil) {
      formData.append('Repeat', formValue.repeat);
      formData.append('RepeatUntil', toPlainDate(toDate(formValue.repeatUntil)!));
    }

    const request: Observable<any> =
      this.isEdit && this.eventId
        ? this.eventService.updateEvent(this.eventId, formData)
        : this.eventService.createEvent(formData);

    request.subscribe({
      next: (saved?: { id?: string; createdCount?: number | null } | null) => {
        this.submitting.set(false);
        // Saved: leaving for the event page must not ask to discard anything.
        this.eventForm.markAsPristine();
        const count = saved?.createdCount ?? 1;
        this.messageService.add({
          severity: 'success',
          summary: 'Succes',
          detail: count > 1 ? this.ls.translate('event_repeat_saved', { count }) : 'Evenement opgeslagen',
        });
        setTimeout(() => this.router.navigate(this.afterSaveRoute(saved?.id)), 1000);
      },
      error: () => {
        this.submitting.set(false);
        this.messageService.add({ severity: 'error', summary: 'Fout', detail: 'Opslaan mislukt' });
      },
    });
  }

  /**
   * Where to go after saving: the events list, or in the mobile app the saved event, so the app (which
   * shows events natively) lands on it when the SPA hands the route back.
   */
  private afterSaveRoute(createdId?: string): string[] {
    const id = this.isEdit ? this.eventId : createdId;
    return this.embedded.isEmbedded && id ? ['/events', id] : ['/events'];
  }
}

function toDate(value: unknown): Date | null {
  if (!value) return null;
  const date = value instanceof Date ? value : new Date(value as string);
  return Number.isNaN(date.getTime()) ? null : date;
}

/** The poll's plain-text description as editor HTML: escaped, a paragraph per line. */
export function plainTextToHtml(text: string | null | undefined): string {
  if (!text?.trim()) return '';
  const escape = (line: string) =>
    line.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
  return text
    .split(/\r?\n/)
    .map((line) => `<p>${line.trim() ? escape(line) : '<br>'}</p>`)
    .join('');
}
