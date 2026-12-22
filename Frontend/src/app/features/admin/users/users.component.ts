import {
  Component,
  ChangeDetectionStrategy,
  inject,
  signal,
  computed,
  OnInit,
  OnDestroy,
} from '@angular/core';
import { catchError, finalize, interval, of, Subscription, switchMap, takeWhile } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { CurrencyPipe } from '@angular/common';
import { TableModule } from '@openng/optimus-ui/table';
import { ButtonModule } from '@openng/optimus-ui/button';
import { DialogModule } from '@openng/optimus-ui/dialog';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { CheckboxModule } from '@openng/optimus-ui/checkbox';
import { MessageService, ConfirmationService } from '@openng/optimus-ui/api';
import { ConfirmDialogModule } from '@openng/optimus-ui/confirmdialog';
import { MessageModule } from '@openng/optimus-ui/message';
import { ProgressBarModule } from '@openng/optimus-ui/progressbar';
import { TagModule } from '@openng/optimus-ui/tag';
import { ToggleSwitchModule } from '@openng/optimus-ui/toggleswitch';
import { ApplicationUserService } from '../../users/services/application-user.service';
import {
  ApplicationUserDto,
  ApplicationUserUpdateDto,
} from '../../../core/models/application-user.model';
import { RecalculationJob } from '../../../core/models/recalculation-job.model';
import { LanguageService } from '../../../core/services/language.service';
import { CardModule } from '@openng/optimus-ui/card';
import { MultiSelect } from '@openng/optimus-ui/multiselect';
import { AvatarModule } from '@openng/optimus-ui/avatar';
import { ResolveApiUrlPipe } from '../../../shared/pipes/resolve-api-url.pipe';
import { RoleService } from '../services/role.service';
import { FriendlyDatePipe } from '../../../shared/pipes/friendly-date.pipe';
import { formatPhoneNumber, normalizePhoneNumber, phoneNumberValidator } from '../../../shared/utils/phone-number';

const RECALCULATE_ALL_POLL_INTERVAL_MS = 3000;

@Component({
  selector: 'app-users',
  standalone: true,
  imports: [
    FriendlyDatePipe,
    FormsModule,
    ReactiveFormsModule,
    CurrencyPipe,
    TableModule,
    ButtonModule,
    DialogModule,
    InputTextModule,
    CheckboxModule,
    ConfirmDialogModule,
    CardModule,
    MultiSelect,
    AvatarModule,
    ResolveApiUrlPipe,
    MessageModule,
    ProgressBarModule,
    TagModule,
    ToggleSwitchModule,
  ],
  template: `
    <div class="flex flex-wrap justify-between items-center gap-2 mb-4">
      <h1 class="text-2xl font-bold m-0 text-surface-900 dark:text-surface-0">
        {{ ls.t().users }}
      </h1>
      <div class="flex gap-2">
        <p-button
          icon="pi pi-exclamation-triangle"
          [label]="ls.t().recalculate_all_stats"
          severity="warn"
          [outlined]="true"
          (onClick)="confirmRecalculateAllStats()"
          [loading]="isRecalculateAllRunning()"
        ></p-button>
        <p-button
          icon="pi pi-refresh"
          [rounded]="true"
          (onClick)="loadUsers()"
          [ariaLabel]="ls.t().refresh"
        ></p-button>
      </div>
    </div>
    <p-confirm-dialog></p-confirm-dialog>

    @if (recalculateAllJob(); as job) {
      <p-message
        [severity]="
          job.status === 'Failed' ? 'error' : job.status === 'Completed' ? 'success' : 'warn'
        "
        [closable]="job.status === 'Completed' || job.status === 'Failed'"
        (onClose)="recalculateAllJob.set(null)"
        class="w-full mb-4"
      >
        <div class="flex flex-col gap-2 w-full">
          <span>{{ recalculateAllStatusMessage() }}</span>
          @if (job.status === 'Pending' || job.status === 'Running') {
            <p-progress-bar [value]="recalculateAllProgress()" [showValue]="true"></p-progress-bar>
          }
        </div>
      </p-message>
    }

    <p-card>
      <div class="flex flex-wrap gap-4 mb-4">
        <label class="flex items-center gap-2 cursor-pointer">
          <p-toggleswitch [ngModel]="onlyPending()" (ngModelChange)="onlyPending.set($event)" inputId="onlyPending" />
          <span>{{ ls.t().users_filter_pending }} ({{ pendingCount() }})</span>
        </label>
        <label class="flex items-center gap-2 cursor-pointer">
          <p-toggleswitch [ngModel]="showArchived()" (ngModelChange)="showArchived.set($event)" inputId="showArchived" />
          <span>{{ ls.t().users_show_archived }}</span>
        </label>
      </div>
      <p-table class="responsive-stack-table"
        stripedRows
        [value]="visibleUsers()"
        [loading]="loading()"
        [paginator]="true"
        [rows]="10"
        [totalRecords]="visibleUsers().length"

      >
        <ng-template #header>
          <tr>
            <th>{{ ls.t().username }}</th>
            <th>{{ ls.t().full_name }}</th>
            <th>{{ ls.t().balance }}</th>
            <th>{{ ls.t().last_ordered }}</th>
            <th class="w-32">{{ ls.t().actions }}</th>
          </tr>
        </ng-template>
        <ng-template #body let-user>
          <tr>
            <td [attr.data-label]="ls.t().username">
              <div class="flex items-center gap-3">
                <p-avatar
                  [image]="(user.profilePictureUrl | resolveApiUrl) || undefined"
                  [label]="
                    !user.profilePictureUrl
                      ? $safeNavigationMigration(user.fullName?.substring(0, 1))
                      : undefined
                  "
                  shape="circle"
                  size="normal"
                >
                </p-avatar>
                <span>{{ user.userName }}</span>
                @if (user.membershipPending) {
                  <p-tag severity="warn" [value]="ls.t().user_tag_pending" />
                }
                @if (user.archivedOn) {
                  <p-tag severity="secondary" [value]="ls.t().user_tag_archived" />
                }
              </div>
            </td>
            <td [attr.data-label]="ls.t().full_name">{{ user.fullName }}</td>
            <td [attr.data-label]="ls.t().balance">{{ user.saldo | currency: 'EUR' }}</td>
            <td [attr.data-label]="ls.t().last_ordered">
              {{ user.lastOrdered ? (user.lastOrdered | friendlyDate) : ls.t().never }}
            </td>
            <td [attr.data-label]="ls.t().actions">
              <div class="flex gap-2">
                @if (user.membershipPending && !user.archivedOn) {
                  <p-button
                    icon="pi pi-check"
                    [label]="ls.t().approve_user"
                    size="small"
                    severity="success"
                    (onClick)="confirmApprove(user)"
                    [loading]="approvingUserId() === user.id"
                  ></p-button>
                }
                <p-button
                  icon="pi pi-pencil"
                  [rounded]="true"
                  [text]="true"
                  severity="info"
                  (onClick)="openEditDialog(user)"
                  [ariaLabel]="ls.t().edit"
                ></p-button>
                <p-button
                  icon="pi pi-refresh"
                  [rounded]="true"
                  [text]="true"
                  severity="secondary"
                  (onClick)="recalculateStats(user.id)"
                  [loading]="recalculatingUserId() === user.id"
                  ariaLabel="Statistieken herberekenen"
                ></p-button>
                @if (!user.archivedOn) {
                  <p-button
                    icon="pi pi-trash"
                    [rounded]="true"
                    [text]="true"
                    severity="danger"
                    (onClick)="confirmDelete(user)"
                    [loading]="deletingUserId() === user.id"
                    [ariaLabel]="ls.t().delete"
                  ></p-button>
                }
              </div>
            </td>
          </tr>
        </ng-template>
        <ng-template #emptymessage>
          <tr>
            <td colspan="5" class="text-center p-4 text-surface-500">{{ ls.t().no_users }}</td>
          </tr>
        </ng-template>
      </p-table>
    </p-card>

    <p-dialog
      [header]="ls.t().edit_user"
      [(visible)]="editDialogVisible"
      [modal]="true"
      [style]="{ width: '500px' }"
      [breakpoints]="{ '768px': '90vw' }"
    >
      @if (editingUserProfilePictureUrl()) {
        <div
          class="flex flex-col items-center gap-3 mb-6 p-4 bg-surface-50 dark:bg-surface-900 rounded-xl border border-surface-200 dark:border-surface-700"
        >
          <p-avatar
            [image]="(editingUserProfilePictureUrl() | resolveApiUrl)!"
            size="xlarge"
            shape="circle"
            class="shadow-md border-2 border-white dark:border-surface-800"
          ></p-avatar>
          <p-button
            [label]="ls.t().remove_profile_picture"
            icon="pi pi-trash"
            [text]="true"
            severity="danger"
            size="small"
            (onClick)="confirmRemoveProfilePicture()"
          ></p-button>
        </div>
      }

      <form [formGroup]="editForm" (ngSubmit)="saveEdit()" class="flex flex-col gap-4 mt-2">
        <div class="flex flex-col gap-2">
          <label for="userName">{{ ls.t().username }}</label>
          <input pInputText id="userName" formControlName="userName" class="w-full" />
        </div>

        <div class="flex flex-col gap-2">
          <label for="name">{{ ls.t().first_name }}</label>
          <input pInputText id="name" formControlName="name" class="w-full" />
        </div>

        <div class="flex flex-col gap-2">
          <label for="surname">{{ ls.t().last_name }}</label>
          <input pInputText id="surname" formControlName="surname" class="w-full" />
        </div>

        <div class="flex flex-col gap-2">
          <label for="email">{{ ls.t().email }}</label>
          <input pInputText id="email" type="email" formControlName="email" class="w-full" />
        </div>

        <div class="flex items-center gap-2">
          <p-checkbox
            formControlName="emailConfirmed"
            [binary]="true"
            inputId="emailConfirmed"
          ></p-checkbox>
          <label for="emailConfirmed">{{ ls.t().email_confirmed }}</label>
        </div>

        <div class="flex flex-col gap-2">
          <label for="phoneNumber">{{ ls.t().phone_number }}</label>
          <input pInputText id="phoneNumber" type="tel" formControlName="phoneNumber" class="w-full"
            aria-describedby="phoneNumber-hint" [attr.aria-invalid]="editForm.controls.phoneNumber.invalid" />
          @if (editForm.controls.phoneNumber.invalid) {
            <small class="text-red-600 dark:text-red-400" role="alert">{{ ls.t().phone_number_invalid }}</small>
          }
          <small id="phoneNumber-hint" class="text-surface-600 dark:text-surface-300">{{ ls.t().phone_number_hint }}</small>
        </div>

        <div class="flex items-center gap-2">
          <p-checkbox
            formControlName="phoneNumberConfirmed"
            [binary]="true"
            inputId="phoneNumberConfirmed"
          ></p-checkbox>
          <label for="phoneNumberConfirmed">{{ ls.t().phone_number_confirmed }}</label>
        </div>

        <div class="flex flex-col gap-2">
          <label for="password">{{ ls.t().new_password_help }}</label>
          <input
            pInputText
            id="password"
            type="password"
            formControlName="password"
            class="w-full"
          />
        </div>

        <div class="flex flex-col gap-2">
          <label for="roles">{{ ls.t().roles }}</label>
          <p-multiselect
            id="roles"
            formControlName="roles"
            [options]="availableRoles()"
            optionLabel="label"
            optionValue="value"
            [placeholder]="ls.t().select_roles"
            class="w-full"
            display="chip"
          ></p-multiselect>
        </div>
      </form>

      <ng-template #footer>
        <p-button
          [label]="ls.t().cancel"
          icon="pi pi-times"
          [text]="true"
          severity="secondary"
          (onClick)="editDialogVisible.set(false)"
        ></p-button>
        <p-button
          [label]="ls.t().save"
          icon="pi pi-check"
          (onClick)="saveEdit()"
          [loading]="saving()"
          [disabled]="editForm.invalid"
        ></p-button>
      </ng-template>
    </p-dialog>
  `,
  styles: ``,
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [ConfirmationService],
})
export default class UsersComponent implements OnInit, OnDestroy {
  private readonly userService = inject(ApplicationUserService);
  private readonly roleService = inject(RoleService);
  private readonly fb = inject(FormBuilder);
  private readonly messageService = inject(MessageService);
  private readonly confirmationService = inject(ConfirmationService);
  ls = inject(LanguageService);

  users = signal<ApplicationUserDto[]>([]);
  /** Only accounts waiting for approval (they get the User role with "Goedkeuren"). */
  onlyPending = signal<boolean>(false);
  /** Archived (anonymised) accounts stay listed for their saldo, but are hidden by default. */
  showArchived = signal<boolean>(false);
  approvingUserId = signal<string | null>(null);
  pendingCount = computed(() => this.users().filter((u) => u.membershipPending && !u.archivedOn).length);
  visibleUsers = computed(() =>
    this.users().filter(
      (u) =>
        (this.showArchived() || !u.archivedOn) && (!this.onlyPending() || (u.membershipPending && !u.archivedOn)),
    ),
  );
  totalRecords = signal<number>(0);
  loading = signal<boolean>(false);

  editDialogVisible = signal<boolean>(false);
  editingUserId = signal<string | null>(null);
  editingUserProfilePictureUrl = signal<string | null>(null);
  saving = signal<boolean>(false);
  deletingUserId = signal<string | null>(null);
  recalculatingUserId = signal<string | null>(null);
  availableRoles = signal<{ label: string; value: string }[]>([]);

  recalculateAllJob = signal<RecalculationJob | null>(null);
  private recalculateAllPollSubscription: Subscription | null = null;

  isRecalculateAllRunning = computed(() => {
    const job = this.recalculateAllJob();
    return job?.status === 'Pending' || job?.status === 'Running';
  });

  recalculateAllProgress = computed(() => {
    const job = this.recalculateAllJob();
    if (!job || job.totalUsers === 0) return 0;
    return Math.round((job.processedUsers / job.totalUsers) * 100);
  });

  recalculateAllStatusMessage = computed(() => {
    const job = this.recalculateAllJob();
    if (!job) return '';
    switch (job.status) {
      case 'Completed':
        return this.ls.translate('recalculate_all_stats_completed', {
          processed: job.processedUsers,
          total: job.totalUsers,
          failed: job.failedUsers,
        });
      case 'Failed':
        return this.ls.translate('recalculate_all_stats_failed', { error: job.errorMessage ?? '' });
      default:
        return this.ls.translate('recalculate_all_stats_running', {
          processed: job.processedUsers,
          total: job.totalUsers,
          failed: job.failedUsers,
        });
    }
  });

  editForm = this.fb.nonNullable.group({
    userName: [{ value: '', disabled: true }, Validators.required],
    email: [''],
    emailConfirmed: [false],
    phoneNumber: ['', phoneNumberValidator],
    phoneNumberConfirmed: [false],
    name: [''],
    surname: [''],
    password: [''],
    roles: [[] as string[]],
  });

  ngOnInit(): void {
    this.loadUsers();
    this.loadRoles();
    this.checkForRunningRecalculateAllJob();
  }

  ngOnDestroy(): void {
    this.recalculateAllPollSubscription?.unsubscribe();
  }

  loadUsers(): void {
    this.loading.set(true);
    this.userService.getAdminUsers().subscribe({
      next: (data) => {
        this.users.set(data.items);
        this.totalRecords.set(data.totalCount);
        this.loading.set(false);
      },
      error: () => {
        this.messageService.add({
          severity: 'error',
          summary: this.ls.t().error,
          detail: this.ls.t().load_failed,
        });
        this.loading.set(false);
      },
    });
  }

  loadRoles(): void {
    this.roleService.getAdminRoles().subscribe({
      next: (roles) => {
        this.availableRoles.set(roles.map((r) => ({ label: r.name, value: r.name })));
      },
      error: () => {
        console.error('Failed to load roles for multiselect');
      },
    });
  }

  openEditDialog(user: ApplicationUserDto): void {
    this.editingUserId.set(user.id);
    this.saving.set(false);
    this.editForm.reset();

    // Set dialog visible immediately while loading details to give faster feedback
    this.editDialogVisible.set(true);

    this.userService.getUser(user.id).subscribe({
      next: (details) => {
        this.editForm.patchValue({
          userName: details.userName,
          email: details.email ?? '',
          emailConfirmed: details.emailConfirmed,
          phoneNumber: formatPhoneNumber(details.phoneNumber),
          phoneNumberConfirmed: details.phoneNumberConfirmed,
          name: details.name ?? '',
          surname: details.surname ?? '',
          password: '',
          roles: details.roles ?? [],
        });
        this.editingUserProfilePictureUrl.set(details.profilePictureUrl ?? null);
      },
      error: () => {
        this.messageService.add({
          severity: 'error',
          summary: this.ls.t().error,
          detail: this.ls.t().load_failed,
        });
        this.editDialogVisible.set(false);
      },
    });
  }

  saveEdit(): void {
    if (this.editForm.invalid) return;

    const id = this.editingUserId();
    if (!id) return;

    this.saving.set(true);
    const formValue = this.editForm.getRawValue();

    // Construct DTO taking care to omit empty strings for optional fields if necessary,
    // or passing them. Usually empty strings are okay if the backend accepts it.
    const updateDto: ApplicationUserUpdateDto = {
      userName: formValue.userName,
      email: formValue.email || undefined,
      emailConfirmed: formValue.emailConfirmed,
      // An empty field clears the number; the API stores it as +31612345678
      phoneNumber: normalizePhoneNumber(formValue.phoneNumber) ?? formValue.phoneNumber,
      phoneNumberConfirmed: formValue.phoneNumberConfirmed,
      name: formValue.name || undefined,
      surname: formValue.surname || undefined,
      // Only send password if it has been typed
      ...(formValue.password ? { password: formValue.password } : {}),
      roles: formValue.roles,
    };

    this.userService.updateUser(id, updateDto).subscribe({
      next: () => {
        this.messageService.add({
          severity: 'success',
          summary: this.ls.t().success,
          detail: this.ls.t().user_updated,
        });
        this.editDialogVisible.set(false);
        this.saving.set(false);
        this.loadUsers(); // refresh the list
      },
      error: () => {
        this.messageService.add({
          severity: 'error',
          summary: this.ls.t().error,
          detail: this.ls.t().update_failed,
        });
        this.saving.set(false);
      },
    });
  }

  confirmApprove(user: ApplicationUserDto): void {
    this.confirmationService.confirm({
      message: this.ls.translate('confirm_approve_user', { user: user.fullName || user.userName }),
      header: this.ls.t().approve_user,
      icon: 'pi pi-user-plus',
      accept: () => this.approve(user),
    });
  }

  /** Approving gives the User role (and drops Guest); the account then reaches member data. */
  approve(user: ApplicationUserDto): void {
    this.approvingUserId.set(user.id);
    this.userService
      .getUser(user.id)
      .pipe(
        switchMap((details) =>
          this.userService.updateUser(user.id, {
            emailConfirmed: details.emailConfirmed,
            phoneNumberConfirmed: details.phoneNumberConfirmed,
            roles: [...(details.roles ?? []).filter((r) => r !== 'Guest' && r !== 'User'), 'User'],
          }),
        ),
        finalize(() => this.approvingUserId.set(null)),
      )
      .subscribe({
        next: () => {
          this.messageService.add({
            severity: 'success',
            summary: this.ls.t().success,
            detail: this.ls.translate('user_approved', { user: user.fullName || user.userName }),
          });
          this.loadUsers();
        },
        error: () =>
          this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().update_failed }),
      });
  }

  confirmDelete(user: ApplicationUserDto): void {
    this.confirmationService.confirm({
      message: this.ls.translate('confirm_delete_user', { user: user.userName }),
      header: this.ls.t().confirm_delete_title,
      icon: 'pi pi-exclamation-triangle',
      acceptButtonStyleClass: 'p-button-danger',
      accept: () => {
        this.deleteUser(user.id);
      },
    });
  }
  deleteUser(id: string): void {
    this.deletingUserId.set(id);
    this.userService
      .deleteUser(id)
      .pipe(finalize(() => this.deletingUserId.set(null)))
      .subscribe({
        next: () => {
          this.messageService.add({
            severity: 'success',
            summary: this.ls.t().success,
            detail: this.ls.t().user_deleted,
          });
          this.loadUsers();
        },
        error: () => {
          this.messageService.add({
            severity: 'error',
            summary: this.ls.t().error,
            detail: this.ls.t().delete_failed,
          });
        },
      });
  }

  confirmRemoveProfilePicture(): void {
    this.confirmationService.confirm({
      message: this.ls.t().confirm_remove_profile_picture,
      header: this.ls.t().confirm_delete_title,
      icon: 'pi pi-exclamation-triangle',
      acceptButtonStyleClass: 'p-button-danger',
      accept: () => {
        this.removeProfilePicture();
      },
    });
  }

  removeProfilePicture(): void {
    const id = this.editingUserId();
    if (!id) return;

    this.userService.deleteProfilePicture(id).subscribe({
      next: () => {
        this.messageService.add({
          severity: 'success',
          summary: this.ls.t().success,
          detail: this.ls.t().profile_picture_removed,
        });
        this.editingUserProfilePictureUrl.set(null);
        this.loadUsers(); // Refresh the main list too
      },
      error: () => {
        this.messageService.add({
          severity: 'error',
          summary: this.ls.t().error,
          detail: this.ls.t().delete_failed,
        });
      },
    });
  }

  recalculateStats(id: string): void {
    this.recalculatingUserId.set(id);
    this.userService
      .recalculateUserStats(id)
      .pipe(finalize(() => this.recalculatingUserId.set(null)))
      .subscribe({
        next: () =>
          this.messageService.add({
            severity: 'success',
            summary: this.ls.t().success,
            detail: 'Gebruikersstatistieken zijn herberekend.',
          }),
        error: () =>
          this.messageService.add({
            severity: 'error',
            summary: this.ls.t().error,
            detail: 'Gebruikersstatistieken konden niet worden herberekend.',
          }),
      });
  }

  confirmRecalculateAllStats(): void {
    this.confirmationService.confirm({
      message: this.ls.t().recalculate_all_stats_confirm_message,
      header: this.ls.t().recalculate_all_stats_confirm_title,
      icon: 'pi pi-exclamation-triangle',
      acceptButtonStyleClass: 'p-button-warning',
      accept: () => this.startRecalculateAllStats(),
    });
  }

  private startRecalculateAllStats(): void {
    this.userService
      .startRecalculateAllStats()
      .pipe(
        catchError((err: HttpErrorResponse) => {
          if (err.status === 409 && err.error) {
            // A job is already running server-side; resume polling for it instead of failing.
            return of(err.error as RecalculationJob);
          }
          throw err;
        }),
      )
      .subscribe({
        next: (job) => {
          const alreadyRunning = job.status === 'Running' || job.status === 'Pending';
          this.recalculateAllJob.set(job);
          this.messageService.add({
            severity: alreadyRunning ? 'info' : 'success',
            summary: this.ls.t().success,
            detail: alreadyRunning
              ? this.ls.t().recalculate_all_stats_already_running
              : this.ls.t().recalculate_all_stats_started,
          });
          this.pollRecalculateAllStatus(job.id);
        },
        error: () => {
          this.messageService.add({
            severity: 'error',
            summary: this.ls.t().error,
            detail: this.ls.t().recalculate_all_stats_start_failed,
          });
        },
      });
  }

  private checkForRunningRecalculateAllJob(): void {
    this.userService.getLatestRecalculateAllStatsStatus().subscribe({
      next: (job) => {
        if (job.status === 'Pending' || job.status === 'Running') {
          this.recalculateAllJob.set(job);
          this.pollRecalculateAllStatus(job.id);
        }
      },
      error: () => {
        // No job has ever run yet - nothing to resume.
      },
    });
  }

  private pollRecalculateAllStatus(jobId: string): void {
    this.recalculateAllPollSubscription?.unsubscribe();
    this.recalculateAllPollSubscription = interval(RECALCULATE_ALL_POLL_INTERVAL_MS)
      .pipe(
        switchMap(() => this.userService.getRecalculateAllStatsStatus(jobId)),
        takeWhile((job) => job.status === 'Pending' || job.status === 'Running', true),
      )
      .subscribe({
        next: (job) => {
          this.recalculateAllJob.set(job);
          if (job.status === 'Completed') {
            this.loadUsers();
          }
        },
        error: () => {
          this.messageService.add({
            severity: 'error',
            summary: this.ls.t().error,
            detail: this.ls.t().load_failed,
          });
        },
      });
  }
}
