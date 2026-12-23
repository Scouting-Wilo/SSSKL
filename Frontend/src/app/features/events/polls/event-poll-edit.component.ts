import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { HasUnsavedChanges, warnBeforeUnload } from '../../../core/guards/unsaved-changes.guard';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import {
  AbstractControl,
  FormArray,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { ButtonModule } from '@openng/optimus-ui/button';
import { DatePickerModule } from '@openng/optimus-ui/datepicker';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { TextareaModule } from '@openng/optimus-ui/textarea';
import { MultiSelect } from '@openng/optimus-ui/multiselect';
import { MessageService } from '@openng/optimus-ui/api';
import { LanguageService } from '../../../core/services/language.service';
import { Role } from '../../../core/models/role.model';
import {
  EventPollDto,
  EventPollSave,
  POLL_MAX_OPTIONS,
  POLL_MIN_OPTIONS,
} from '../../../core/models/event-poll.model';
import { EventPollService } from '../services/event-poll.service';
import { RoleService } from '../../admin/services/role.service';

type OptionGroup = FormGroup<{
  id: FormControl<string | null>;
  start: FormControl<Date | null>;
  end: FormControl<Date | null>;
}>;

/** The end, when given, lies after the start. */
const endAfterStart: ValidatorFn = (group: AbstractControl): ValidationErrors | null => {
  const start = group.get('start')?.value as Date | null;
  const end = group.get('end')?.value as Date | null;
  return start && end && end.getTime() <= start.getTime() ? { endBeforeStart: true } : null;
};

/** 2–10 dates, none twice. */
const optionsValid: ValidatorFn = (array: AbstractControl): ValidationErrors | null => {
  const options = (array as FormArray<OptionGroup>).controls.map((c) => c.getRawValue());
  if (options.length < POLL_MIN_OPTIONS || options.length > POLL_MAX_OPTIONS) return { count: true };
  const keys = options
    .filter((o) => o.start)
    .map((o) => `${o.start!.getTime()}|${o.end?.getTime() ?? ''}`);
  return new Set(keys).size === keys.length ? null : { duplicate: true };
};

/** Create (events/polls/new) or edit (events/polls/:id/edit) a date poll. Members only; the app shows it in its WebView. */
@Component({
  selector: 'app-event-poll-edit',
  imports: [
    RouterLink,
    ReactiveFormsModule,
    ButtonModule,
    DatePickerModule,
    InputTextModule,
    TextareaModule,
    MultiSelect,
  ],
  template: `
    <div class="max-w-3xl mx-auto flex flex-col gap-6">
      <div class="flex items-center gap-3">
        <p-button
          icon="pi pi-arrow-left"
          [text]="true"
          severity="secondary"
          [routerLink]="backLink()"
          [ariaLabel]="ls.t().cancel"
        />
        <h1 class="text-3xl font-bold m-0 text-surface-900 dark:text-surface-0">
          {{ pollId ? ls.t().poll_edit : ls.t().poll_new }}
        </h1>
      </div>

      @if (closedMessage()) {
        <p class="text-surface-500">{{ ls.t().poll_edit_closed }}</p>
      } @else {
        <form [formGroup]="form" (ngSubmit)="save()" class="flex flex-col gap-5">
          <div class="flex flex-col gap-2">
            <label for="poll-title" class="font-bold">{{ ls.t().poll_title }}</label>
            <input pInputText id="poll-title" formControlName="title" maxlength="200" autocomplete="off" />
            @if (form.controls.title.touched && form.controls.title.invalid) {
              <small class="text-red-600 dark:text-red-400">{{ ls.t().required }}</small>
            }
          </div>

          <div class="flex flex-col gap-2">
            <label for="poll-description" class="font-bold">{{ ls.t().poll_description }}</label>
            <textarea pTextarea id="poll-description" formControlName="description" rows="4" maxlength="2000"></textarea>
          </div>

          <fieldset class="border-0 p-0 m-0 flex flex-col gap-3" formArrayName="options">
            <legend class="font-bold mb-1">{{ ls.t().poll_options }}</legend>
            <small class="text-surface-500">{{ ls.t().poll_options_hint }}</small>
            @for (option of options.controls; track option; let i = $index) {
              <div class="option grid grid-cols-1 sm:grid-cols-[1fr_1fr_auto] gap-3 items-end p-3 rounded-lg border" [formGroupName]="i">
                <div class="flex flex-col gap-1">
                  <label [for]="'poll-start-' + i" class="text-sm">{{ ls.t().poll_option_start }} {{ i + 1 }}</label>
                  <p-datepicker
                    [inputId]="'poll-start-' + i"
                    formControlName="start"
                    [showTime]="true"
                    [showIcon]="true"
                    appendTo="body"
                    class="w-full"
                  />
                </div>
                <div class="flex flex-col gap-1">
                  <label [for]="'poll-end-' + i" class="text-sm">{{ ls.t().poll_option_end }}</label>
                  <p-datepicker
                    [inputId]="'poll-end-' + i"
                    formControlName="end"
                    [minDate]="option.controls.start.value"
                    [showTime]="true"
                    [showIcon]="true"
                    [showClear]="true"
                    appendTo="body"
                    class="w-full"
                  />
                </div>
                <p-button
                  icon="pi pi-trash"
                  severity="danger"
                  [text]="true"
                  [ariaLabel]="ls.t().poll_option_remove + ' ' + (i + 1)"
                  [disabled]="options.length <= minOptions"
                  (onClick)="removeOption(i)"
                />
                @if (option.errors?.['endBeforeStart']) {
                  <small class="text-red-600 dark:text-red-400 sm:col-span-3">{{ ls.t().poll_option_end_before_start }}</small>
                }
              </div>
            }
            @if (options.errors?.['duplicate']) {
              <small class="text-red-600 dark:text-red-400">{{ ls.t().poll_options_duplicate }}</small>
            }
            @if (options.errors?.['count']) {
              <small class="text-red-600 dark:text-red-400">{{ ls.t().poll_options_count }}</small>
            }
            <div>
              <p-button
                [label]="ls.t().poll_option_add"
                icon="pi pi-plus"
                severity="secondary"
                [outlined]="true"
                [disabled]="options.length >= maxOptions"
                (onClick)="addOption(); form.markAsDirty()"
              />
            </div>
          </fieldset>

          <div class="flex flex-col gap-2">
            <label for="poll-deadline" class="font-bold">{{ ls.t().poll_deadline_label }}</label>
            <p-datepicker
              inputId="poll-deadline"
              formControlName="deadline"
              [showTime]="true"
              [showIcon]="true"
              [showClear]="true"
              appendTo="body"
              class="w-full"
            />
            <small class="text-surface-500">{{ ls.t().poll_deadline_hint }}</small>
          </div>

          <div class="flex flex-col gap-2">
            <label for="poll-roles" class="font-bold">{{ ls.t().poll_roles }}</label>
            <p-multiselect
              inputId="poll-roles"
              formControlName="requiredRoles"
              [options]="roles()"
              optionLabel="name"
              optionValue="name"
              display="chip"
              appendTo="body"
              class="w-full"
            />
            <small class="text-surface-500">{{ ls.t().poll_roles_hint }}</small>
          </div>

          <div class="flex justify-end gap-3">
            <p-button [label]="ls.t().cancel" [text]="true" severity="secondary" [routerLink]="backLink()" />
            <p-button
              type="submit"
              [label]="ls.t().save"
              icon="pi pi-check"
              [loading]="saving()"
              [disabled]="form.invalid || saving()"
            />
          </div>
        </form>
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
    `,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(window:beforeunload)': 'onBeforeUnload($event)' },
})
export default class EventPollEditComponent implements OnInit, HasUnsavedChanges {
  private readonly pollService = inject(EventPollService);
  private readonly roleService = inject(RoleService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly messages = inject(MessageService);
  readonly ls = inject(LanguageService);

  readonly minOptions = POLL_MIN_OPTIONS;
  readonly maxOptions = POLL_MAX_OPTIONS;

  readonly roles = signal<Role[]>([]);
  readonly saving = signal(false);
  readonly closedMessage = signal(false);
  pollId: string | null = null;

  readonly form = new FormGroup({
    title: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(200), notBlank] }),
    description: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(2000)] }),
    deadline: new FormControl<Date | null>(null),
    requiredRoles: new FormControl<string[]>([], { nonNullable: true }),
    options: new FormArray<OptionGroup>([], { validators: optionsValid }),
  });

  get options(): FormArray<OptionGroup> {
    return this.form.controls.options;
  }

  ngOnInit(): void {
    this.pollId = this.route.snapshot.paramMap.get('id');
    if (this.pollId) {
      this.pollService.getPoll(this.pollId).subscribe({
        next: (poll) => this.apply(poll),
        error: () =>
          this.messages.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().poll_load_failed }),
      });
    } else {
      for (let i = 0; i < POLL_MIN_OPTIONS; i++) this.addOption();
    }
    this.roleService.getAllRoles().subscribe({
      next: (roles) => this.roles.set(roles),
      error: () => this.roles.set([]),
    });
  }

  backLink(): string[] {
    return this.pollId ? ['/events/polls', this.pollId] : ['/events'];
  }

  addOption(start: Date | null = null, end: Date | null = null, id: string | null = null): void {
    if (this.options.length >= POLL_MAX_OPTIONS) return;
    this.options.push(
      new FormGroup(
        {
          id: new FormControl<string | null>(id),
          start: new FormControl<Date | null>(start, Validators.required),
          end: new FormControl<Date | null>(end),
        },
        { validators: endAfterStart },
      ),
    );
  }

  removeOption(index: number): void {
    if (this.options.length <= POLL_MIN_OPTIONS) return;
    this.options.removeAt(index);
    this.form.markAsDirty();
  }

  private apply(poll: EventPollDto): void {
    if (poll.isClosed || !poll.canManage) {
      this.closedMessage.set(true);
      return;
    }
    this.form.patchValue({
      title: poll.title,
      description: poll.description ?? '',
      deadline: poll.deadline ? new Date(poll.deadline) : null,
      requiredRoles: poll.requiredRoles ?? [],
    });
    this.options.clear();
    for (const option of poll.options) {
      this.addOption(
        new Date(option.startDateTime),
        option.endDateTime ? new Date(option.endDateTime) : null,
        option.id,
      );
    }
  }

  /** The form as the API takes it (UTC ISO times). */
  toSave(): EventPollSave {
    const value = this.form.getRawValue();
    return {
      title: value.title.trim(),
      description: value.description.trim() || null,
      deadline: value.deadline ? value.deadline.toISOString() : null,
      requiredRoles: value.requiredRoles,
      options: value.options.map((o) => ({
        id: o.id,
        startDateTime: o.start!.toISOString(),
        endDateTime: o.end ? o.end.toISOString() : null,
      })),
    };
  }

  hasUnsavedChanges(): boolean {
    return this.form.dirty;
  }

  onBeforeUnload(event: BeforeUnloadEvent): void {
    warnBeforeUnload(event, this.hasUnsavedChanges());
  }

  save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.saving.set(true);
    const request = this.pollId
      ? this.pollService.updatePoll(this.pollId, this.toSave())
      : this.pollService.createPoll(this.toSave());
    request.subscribe({
      next: (poll) => {
        this.saving.set(false);
        this.form.markAsPristine();
        this.messages.add({ severity: 'success', summary: this.ls.t().success, detail: this.ls.t().poll_saved });
        // In the app the poll page is native: nativePageGuard hands this navigation back to it.
        void this.router.navigate(['/events/polls', poll.id]);
      },
      error: (err: HttpErrorResponse) => {
        this.saving.set(false);
        const detail = typeof err.error?.detail === 'string' ? err.error.detail : this.ls.t().poll_save_failed;
        this.messages.add({ severity: 'error', summary: this.ls.t().error, detail });
      },
    });
  }
}

function notBlank(control: AbstractControl): ValidationErrors | null {
  return typeof control.value === 'string' && control.value.trim().length === 0 ? { required: true } : null;
}
