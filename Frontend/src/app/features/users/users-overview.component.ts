import { Component, ChangeDetectionStrategy, computed, inject, signal, OnInit } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { TableModule } from '@openng/optimus-ui/table';
import { CardModule } from '@openng/optimus-ui/card';
import { ButtonModule } from '@openng/optimus-ui/button';
import { ApplicationUserService } from './services/application-user.service';
import { ApplicationUserDto } from '../../core/models/application-user.model';
import { LanguageService } from '../../core/services/language.service';
import { AvatarModule } from '@openng/optimus-ui/avatar';
import { ResolveApiUrlPipe } from '../../shared/pipes/resolve-api-url.pipe';
import { UserProfileDrawerService } from '../../core/services/user-profile-drawer.service';
import { AuthService } from '../../core/auth/auth.service';
import { LoadErrorComponent } from '../../shared/components/load-error/load-error.component';

@Component({
  selector: 'app-users-overview',
  standalone: true,
  imports: [CurrencyPipe, TableModule, CardModule, ButtonModule, AvatarModule, ResolveApiUrlPipe, LoadErrorComponent],
  template: `
    <div class="flex justify-between items-center mb-4">
      <h1 class="text-2xl font-bold m-0 text-surface-900 dark:text-surface-0">
        {{ ls.t().user_overview }}
      </h1>
      <p-button
        icon="pi pi-refresh"
        [rounded]="true"
        (onClick)="loadUsers()"
        [ariaLabel]="ls.t().refresh"
      ></p-button>
    </div>

    <p-card>
      <p-table stripedRows [value]="users()" [loading]="loading()">
        <ng-template #header>
          <tr>
            <th pSortableColumn="fullName">
              {{ ls.t().name }} <p-sortIcon field="fullName"></p-sortIcon>
            </th>
            <th pSortableColumn="saldo">
              {{ ls.t().balance }} <p-sortIcon field="saldo"></p-sortIcon>
            </th>
          </tr>
        </ng-template>
        <ng-template #body let-user>
          <tr>
            <td>
              <button type="button" class="member-link" (click)="drawerService.open(user.id)"
                [attr.aria-label]="ls.translate('open_profile_of', { name: user.fullName })">
                <p-avatar
                  [image]="(user.profilePictureUrl | resolveApiUrl) || undefined"
                  [label]="
                    !user.profilePictureUrl
                      ? $safeNavigationMigration(user.fullName?.substring(0, 1))
                      : undefined
                  "
                  shape="circle"
                  size="normal"
                ></p-avatar>
                <span class="font-medium">{{ user.fullName }}</span>
              </button>
            </td>
            <td>{{ user.saldo | currency: 'EUR' }}</td>
          </tr>
        </ng-template>
        @if (isAdmin() && users().length) {
          <ng-template #footer>
            <tr>
              <td class="font-bold">{{ ls.t().saldo_total }}</td>
              <td class="font-bold" [class.text-red-600]="totalSaldo() < 0">{{ totalSaldo() | currency: 'EUR' }}</td>
            </tr>
          </ng-template>
        }
        <ng-template #emptymessage>
          <tr>
            <td colspan="2" class="text-center p-4 text-surface-500">
              @if (loadError()) {
                <app-load-error [retrying]="loading()" (retry)="loadUsers()" />
              } @else {
                {{ ls.t().no_users }}
              }
            </td>
          </tr>
        </ng-template>
      </p-table>
    </p-card>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class UsersOverviewComponent implements OnInit {
  private readonly userService = inject(ApplicationUserService);
  protected readonly drawerService = inject(UserProfileDrawerService);
  protected readonly authService = inject(AuthService);
  ls = inject(LanguageService);

  users = signal<ApplicationUserDto[]>([]);
  loading = signal<boolean>(false);
  loadError = signal(false);

  /** Admins see the sum of everyone's saldo below the list (what the club owes its members, or is owed). */
  readonly isAdmin = computed(() => this.authService.currentUser()?.roles?.includes('Admin') ?? false);
  readonly totalSaldo = computed(() => Math.round(this.users().reduce((sum, u) => sum + u.saldo, 0) * 100) / 100);

  ngOnInit(): void {
    this.loadUsers();
  }

  loadUsers(): void {
    this.loading.set(true);
    this.userService.getUsers().subscribe({
      next: (data) => {
        // Sort by saldo ascending as requested
        const sortedData = [...data.items].sort((a, b) => a.saldo - b.saldo);
        this.users.set(sortedData);
        this.loadError.set(false);
        this.loading.set(false);
      },
      error: () => {
        this.users.set([]);
        this.loadError.set(true);
        this.loading.set(false);
      },
    });
  }
}
