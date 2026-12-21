import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CurrencyPipe } from '@angular/common';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { MessageService } from '@openng/optimus-ui/api';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { DatePickerModule } from '@openng/optimus-ui/datepicker';
import { SelectModule } from '@openng/optimus-ui/select';
import { TableLazyLoadEvent, TableModule } from '@openng/optimus-ui/table';
import { AUDIT_CATEGORIES, AuditCategory, AuditEntryDto } from '../../../core/models/audit.model';
import { ApplicationUserDto } from '../../../core/models/application-user.model';
import { LanguageService } from '../../../core/services/language.service';
import { ApplicationUserService } from '../../users/services/application-user.service';
import { AuditService } from '../services/audit.service';
import { FriendlyDatePipe } from '../../../shared/pipes/friendly-date.pipe';

export interface AuditChange {
  key: string;
  before?: string;
  after?: string;
}

const PAGE_SIZE = 25;

/** Formats one stored value for the changes column. */
export function formatAuditValue(value: unknown): string {
  if (value === null || value === undefined || value === '') return '—';
  if (typeof value === 'boolean') return value ? 'ja' : 'nee';
  if (typeof value === 'object') return JSON.stringify(value);
  return String(value);
}

function parse(json: string | null | undefined): Record<string, unknown> {
  if (!json) return {};
  try {
    const value: unknown = JSON.parse(json);
    return value && typeof value === 'object' && !Array.isArray(value) ? (value as Record<string, unknown>) : {};
  } catch {
    return {};
  }
}

/** The changed values of an entry, in the order the server wrote them. */
export function auditChanges(entry: Pick<AuditEntryDto, 'before' | 'after'>): AuditChange[] {
  const before = parse(entry.before);
  const after = parse(entry.after);
  const keys = [...new Set([...Object.keys(after), ...Object.keys(before)])];
  return keys.map(key => ({
    key,
    before: key in before ? formatAuditValue(before[key]) : undefined,
    after: key in after ? formatAuditValue(after[key]) : undefined
  }));
}

@Component({
  selector: 'app-audit-log',
  imports: [FriendlyDatePipe, ReactiveFormsModule, CurrencyPipe, TableModule, ButtonModule, CardModule, SelectModule, DatePickerModule],
  template: `
    <div class="flex flex-wrap justify-between items-center gap-2 mb-2">
      <h1 class="text-2xl font-bold m-0 text-surface-900 dark:text-surface-0">{{ ls.t().audit_log }}</h1>
      <p-button icon="pi pi-refresh" [rounded]="true" (onClick)="reload()" [ariaLabel]="ls.t().refresh"></p-button>
    </div>
    <p class="mt-0 mb-4 text-surface-600 dark:text-surface-300">{{ ls.t().audit_log_description }}</p>

    <p-card>
      <form [formGroup]="filters" class="grid grid-cols-1 md:grid-cols-4 gap-3 mb-4 items-end">
        <div class="flex flex-col gap-2">
          <label for="audit-category">{{ ls.t().audit_category }}</label>
          <p-select inputId="audit-category" formControlName="category" [options]="categoryOptions()" optionLabel="label"
            optionValue="value" [placeholder]="ls.t().audit_all_categories" [showClear]="true" class="w-full"></p-select>
        </div>
        <div class="flex flex-col gap-2">
          <label for="audit-user">{{ ls.t().audit_user }}</label>
          <p-select inputId="audit-user" formControlName="userId" [options]="users()" optionLabel="label" optionValue="id"
            [filter]="true" filterBy="label" [placeholder]="ls.t().audit_all_users" [showClear]="true" class="w-full"></p-select>
        </div>
        <div class="flex flex-col gap-2">
          <label for="audit-period">{{ ls.t().audit_period }}</label>
          <p-datepicker inputId="audit-period" formControlName="period" selectionMode="range" [readonlyInput]="true"
            [showButtonBar]="true" dateFormat="dd-mm-yy" class="w-full" appendTo="body"></p-datepicker>
        </div>
        <div>
          <p-button [label]="ls.t().audit_clear_filters" icon="pi pi-filter-slash" [text]="true" severity="secondary"
            (onClick)="clearFilters()"></p-button>
        </div>
      </form>

      <p-table class="responsive-stack-table" stripedRows [value]="entries()" [loading]="loading()" [paginator]="true"
        [rows]="pageSize" [first]="first()" [totalRecords]="totalRecords()" [lazy]="true" (onLazyLoad)="onLazyLoad($event)">
        <ng-template #header>
          <tr>
            <th>{{ ls.t().audit_when }}</th>
            <th>{{ ls.t().audit_actor }}</th>
            <th>{{ ls.t().audit_action }}</th>
            <th>{{ ls.t().audit_target }}</th>
            <th class="text-right">{{ ls.t().audit_amount }}</th>
            <th>{{ ls.t().audit_changes }}</th>
          </tr>
        </ng-template>
        <ng-template #body let-entry>
          <tr>
            <td [attr.data-label]="ls.t().audit_when" class="whitespace-nowrap">{{ entry.createdOn | friendlyDate }}</td>
            <td [attr.data-label]="ls.t().audit_actor">{{ entry.actorName || ls.t().audit_system }}</td>
            <td [attr.data-label]="ls.t().audit_action">{{ actionLabel(entry.action) }}</td>
            <td [attr.data-label]="ls.t().audit_target">
              {{ entry.targetName || entry.targetUserName || '—' }}
              @if (entry.targetName && entry.targetUserName) {
                <span class="block text-xs text-surface-500">{{ entry.targetUserName }}</span>
              }
            </td>
            <td [attr.data-label]="ls.t().audit_amount" class="text-right whitespace-nowrap" [class]="amountClass(entry.amount)">
              @if (entry.amount !== null && entry.amount !== undefined) {
                {{ entry.amount > 0 ? '+' : '' }}{{ entry.amount | currency:'EUR' }}
              }
            </td>
            <td [attr.data-label]="ls.t().audit_changes">
              <ul class="list-none m-0 p-0 text-sm">
                @for (change of changes(entry); track change.key) {
                  <li class="break-words">
                    <span class="font-medium">{{ change.key }}</span>:
                    @if (change.before !== undefined && change.after !== undefined) {
                      <span class="line-through text-surface-500">{{ change.before }}</span> → {{ change.after }}
                    } @else {
                      {{ change.after ?? change.before }}
                    }
                  </li>
                }
              </ul>
            </td>
          </tr>
        </ng-template>
        <ng-template #emptymessage>
          <tr>
            <td colspan="6" class="text-center p-4 text-surface-500">{{ ls.t().audit_empty }}</td>
          </tr>
        </ng-template>
      </p-table>
    </p-card>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export default class AuditLogComponent implements OnInit {
  private readonly auditService = inject(AuditService);
  private readonly userService = inject(ApplicationUserService);
  private readonly messageService = inject(MessageService);
  private readonly destroyRef = inject(DestroyRef);
  readonly ls = inject(LanguageService);

  readonly pageSize = PAGE_SIZE;
  readonly entries = signal<AuditEntryDto[]>([]);
  readonly totalRecords = signal(0);
  readonly loading = signal(false);
  readonly first = signal(0);
  readonly users = signal<{ id: string; label: string }[]>([]);

  readonly filters = new FormGroup({
    category: new FormControl<AuditCategory | null>(null),
    userId: new FormControl<string | null>(null),
    period: new FormControl<(Date | null)[] | null>(null)
  });

  readonly categoryOptions = computed(() => {
    const t = this.ls.t() as Record<string, string>;
    return AUDIT_CATEGORIES.map(value => ({ value, label: t[`audit_category_${value}`] ?? value }));
  });

  private readonly changeCache = new WeakMap<AuditEntryDto, AuditChange[]>();

  ngOnInit(): void {
    this.userService.getUsers().subscribe({
      next: page => this.users.set(page.items.map((u: ApplicationUserDto) => ({ id: u.id, label: u.fullName || u.userName }))),
      error: () => this.users.set([])
    });

    this.filters.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      const period = this.filters.controls.period.value;
      // Wait for the second date of a range.
      if (period && period[0] && !period[1]) return;
      this.first.set(0);
      this.load(0);
    });
  }

  actionLabel(action: string): string {
    const t = this.ls.t() as Record<string, string>;
    return t[`audit_action_${action}`] ?? action;
  }

  amountClass(amount: number | null | undefined): string {
    if (!amount) return '';
    return amount > 0 ? 'text-green-700 dark:text-green-400' : 'text-red-700 dark:text-red-400';
  }

  changes(entry: AuditEntryDto): AuditChange[] {
    let changes = this.changeCache.get(entry);
    if (!changes) {
      changes = auditChanges(entry);
      this.changeCache.set(entry, changes);
    }
    return changes;
  }

  onLazyLoad(event: TableLazyLoadEvent): void {
    const skip = event.first ?? 0;
    this.first.set(skip);
    this.load(skip);
  }

  reload(): void {
    this.load(this.first());
  }

  clearFilters(): void {
    this.filters.reset({ category: null, userId: null, period: null });
  }

  private load(skip: number): void {
    const { category, userId, period } = this.filters.getRawValue();
    const [start, end] = period ?? [];
    // The period covers whole local days: from the start of the first to the start of the day after the last.
    const from = start ? startOfDay(start) : null;
    const to = start ? addDays(startOfDay(end ?? start), 1) : null;

    this.loading.set(true);
    this.auditService.getEntries({
      category,
      userId,
      from: from?.toISOString() ?? null,
      to: to?.toISOString() ?? null,
      skip,
      take: PAGE_SIZE
    }).subscribe({
      next: page => {
        this.entries.set(page.items);
        this.totalRecords.set(page.totalCount);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().load_failed });
      }
    });
  }
}

function startOfDay(date: Date): Date {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate());
}

function addDays(date: Date, days: number): Date {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate() + days);
}
