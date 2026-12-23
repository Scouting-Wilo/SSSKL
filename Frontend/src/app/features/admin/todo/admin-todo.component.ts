import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { SkeletonModule } from '@openng/optimus-ui/skeleton';
import { LanguageService } from '../../../core/services/language.service';
import { AdminOverviewService, AdminTodo } from '../services/admin-overview.service';

interface TodoRow {
  id: string;
  icon: string;
  count: number;
  label: string;
  action: string;
  link: string;
  queryParams?: Record<string, string>;
}

/** "Te doen": what waits for an admin, each with a way to handle it. The same counts show on the admin menu entries. */
@Component({
  selector: 'app-admin-todo',
  imports: [RouterLink, ButtonModule, CardModule, SkeletonModule],
  providers: [CurrencyPipe],
  template: `
    <h1 class="text-2xl font-bold mt-0 mb-2 text-surface-900 dark:text-surface-0">{{ ls.t().admin_todo }}</h1>
    <p class="mt-0 mb-4 text-surface-600 dark:text-surface-300">{{ ls.t().admin_todo_hint }}</p>

    <p-card>
      @if (loading() && !todo()) {
        <div class="flex flex-col gap-4" aria-hidden="true">
          @for (_ of [1, 2, 3, 4, 5]; track $index) {
            <p-skeleton height="3rem" />
          }
        </div>
      } @else if (failed() && !todo()) {
        <div class="flex flex-col items-center gap-3 py-6 text-center" role="alert">
          <p class="m-0">{{ ls.t().admin_todo_load_failed }}</p>
          <p-button icon="pi pi-refresh" [label]="ls.t().refresh" [outlined]="true" (onClick)="load()" />
        </div>
      } @else {
        @if (todo()?.total === 0) {
          <p class="m-0 mb-4 flex items-center gap-2 text-primary font-medium">
            <i class="pi pi-check-circle" aria-hidden="true"></i>{{ ls.t().admin_todo_all_done }}
          </p>
        }
        <ul class="todo-list">
          @for (row of rows(); track row.id) {
            <li class="todo-row" [class.is-done]="row.count === 0">
              <span class="todo-count" [attr.aria-hidden]="true">{{ row.count }}</span>
              <i [class]="row.icon + ' todo-icon'" aria-hidden="true"></i>
              <span class="flex-1 min-w-0">
                <span class="sr-only">{{ row.count }}</span>
                {{ row.label }}
              </span>
              <p-button
                [label]="row.action"
                size="small"
                [outlined]="row.count === 0"
                [severity]="row.count === 0 ? 'secondary' : 'primary'"
                [routerLink]="row.link"
                [queryParams]="row.queryParams"
              />
            </li>
          }
        </ul>
      }
    </p-card>
  `,
  styles: `
    .todo-list { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; }
    .todo-row { display: flex; align-items: center; gap: 0.75rem; padding: 0.75rem 0; border-bottom: 1px solid var(--p-content-border-color); }
    .todo-row:last-child { border-bottom: none; }
    .todo-count {
      min-width: 2.25rem; height: 2.25rem; border-radius: 9999px; display: inline-flex; align-items: center; justify-content: center;
      font-weight: 700; background: var(--p-primary-color); color: var(--p-primary-contrast-color);
    }
    .todo-icon { color: var(--p-text-muted-color); }
    .is-done .todo-count { background: var(--p-content-hover-background); color: var(--p-text-muted-color); }
    .is-done { color: var(--p-text-muted-color); }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class AdminTodoComponent implements OnInit {
  protected readonly ls = inject(LanguageService);
  private readonly overview = inject(AdminOverviewService);
  private readonly currency = inject(CurrencyPipe);

  protected readonly todo = this.overview.todo;
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);

  protected readonly rows = computed<TodoRow[]>(() => {
    const todo = this.todo();
    if (!todo) return [];
    const t = this.ls.t();
    const belowLabel =
      todo.minimumSaldo === null
        ? t.admin_todo_negative
        : t.admin_todo_below_minimum.replace('{amount}', this.currency.transform(todo.minimumSaldo, 'EUR', 'symbol', '1.2-2', 'nl-NL') ?? '');
    return [
      { id: 'pending', icon: 'pi pi-user-plus', count: todo.pendingAccounts, label: t.admin_todo_pending, action: t.admin_todo_pending_action, link: '/admin/users', queryParams: { pending: '1' } },
      { id: 'corrections', icon: 'pi pi-flag', count: todo.openCorrections, label: t.admin_todo_corrections, action: t.admin_todo_corrections_action, link: '/admin/orders' },
      { id: 'wishes', icon: 'pi pi-lightbulb', count: todo.openProductWishes, label: t.admin_todo_wishes, action: t.admin_todo_wishes_action, link: '/product-wishes' },
      { id: 'stock', icon: 'pi pi-box', count: todo.lowStockProducts, label: t.admin_todo_low_stock.replace('{threshold}', String(todo.lowStockThreshold)), action: t.admin_todo_low_stock_action, link: '/admin/products' },
      { id: 'saldo', icon: 'pi pi-wallet', count: todo.membersBelowMinimum, label: belowLabel, action: t.admin_todo_below_action, link: '/admin/treasury' },
    ];
  });

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.failed.set(false);
    this.overview.refreshTodo(true).subscribe((todo) => {
      this.loading.set(false);
      this.failed.set(todo === null);
    });
  }
}
