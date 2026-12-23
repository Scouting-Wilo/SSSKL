import { Component, ChangeDetectionStrategy, inject, signal, viewChild } from '@angular/core';
import { CommonModule, CurrencyPipe } from '@angular/common';
import { TableModule, TableLazyLoadEvent, Table } from '@openng/optimus-ui/table';
import { ButtonModule } from '@openng/optimus-ui/button';
import { ConfirmDialogModule } from '@openng/optimus-ui/confirmdialog';
import { DialogModule } from '@openng/optimus-ui/dialog';
import { TagModule } from '@openng/optimus-ui/tag';
import { TextareaModule } from '@openng/optimus-ui/textarea';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { OrderService } from './services/order.service';
import { OrderDto } from '../../core/models/order.model';
import { LanguageService } from '../../core/services/language.service';
import { AuthService } from '../../core/auth/auth.service';
import { finalize } from 'rxjs';

import { CardModule } from '@openng/optimus-ui/card';
import { MonthlySpendingComponent } from './monthly-spending/monthly-spending.component';
import { LoadErrorComponent } from '../../shared/components/load-error/load-error.component';
import { FriendlyDatePipe } from '../../shared/pipes/friendly-date.pipe';

@Component({
  selector: 'app-personal-orders',
  standalone: true,
  imports: [FriendlyDatePipe, CommonModule, TableModule, ButtonModule, CurrencyPipe, ConfirmDialogModule, CardModule, MonthlySpendingComponent,
    DialogModule, TagModule, TextareaModule, ReactiveFormsModule, LoadErrorComponent],
  providers: [ConfirmationService],
  template: `
    <p-confirm-dialog />
    
    <div class="flex flex-wrap justify-between items-center gap-2 mb-4">
      <h1 class="text-2xl font-bold m-0 text-surface-900 dark:text-surface-0">{{ ls.t().my_orders }}</h1>
      <p-button icon="pi pi-refresh" [rounded]="true" [text]="false" (onClick)="refreshTable()" [ariaLabel]="ls.t().refresh"></p-button>
    </div>

    <app-monthly-spending class="block mb-4" />

    <p-card>
      <p-table class="responsive-stack-table"
        stripedRows
        #dt
        [value]="orders()"
        [lazy]="true"
        (onLazyLoad)="loadOrders($event)"
        [paginator]="totalRecords() > 15"
        [rows]="15"
        [totalRecords]="totalRecords()"
        [loading]="loading()"
        [rowsPerPageOptions]="[15, 30, 50]"
        [showCurrentPageReport]="true"
        [currentPageReportTemplate]="ls.translate('showing_orders_report', { first: '{first}', last: '{last}', total: '{totalRecords}' })"

      >
        <ng-template #header>
          <tr>
            <th>{{ ls.t().date }}</th>
            <th>{{ ls.t().product }}</th>
            <th>{{ ls.t().amount }}</th>
            <th>{{ ls.t().price }}</th>
            <th class="w-32">{{ ls.t().actions }}</th>
          </tr>
        </ng-template>
        <ng-template #body let-order>
          <tr>
            <td [attr.data-label]="ls.t().date">{{ order.createdOn | friendlyDate }}</td>
            <td [attr.data-label]="ls.t().product">{{ order.productName }}</td>
            <td [attr.data-label]="ls.t().amount">{{ order.amount }}x</td>
            <td class="font-medium text-primary" [attr.data-label]="ls.t().price">{{ order.paid | currency: 'EUR' }}</td>
            <td [attr.data-label]="ls.t().actions">
              @if (order.correctionStatus === 'Pending') {
                <p-tag severity="info" icon="pi pi-clock" [value]="ls.t().correction_pending" />
              } @else if (order.canDelete !== false) {
                <p-button
                  icon="pi pi-trash"
                  [rounded]="true"
                  [text]="true"
                  severity="danger"
                  [loading]="deletingOrderId() === order.id"
                  (onClick)="onDeleteClick(order)"
                  [ariaLabel]="ls.t().delete"
                />
              } @else {
                <div class="flex flex-wrap items-center gap-2">
                  @if (order.correctionStatus === 'Rejected') {
                    <p-tag severity="secondary" [value]="ls.t().correction_rejected" />
                  }
                  <p-button
                    icon="pi pi-flag"
                    [label]="ls.t().order_wrong"
                    [text]="true"
                    size="small"
                    (onClick)="openCorrection(order)"
                    [ariaLabel]="ls.translate('order_wrong_aria', { product: order.productName })"
                  />
                </div>
              }
            </td>
          </tr>
        </ng-template>
        <ng-template #emptymessage>
          <tr>
            <td colspan="5" class="text-center p-8 text-surface-400">
              @if (loadError()) {
                <app-load-error [retrying]="loading()" (retry)="refreshTable()" />
              } @else {
                {{ ls.t().no_orders }}
              }
            </td>
          </tr>
        </ng-template>
      </p-table>
    </p-card>

    <p-dialog [header]="ls.t().correction_title" [modal]="true" [visible]="!!correctionOrder()" (visibleChange)="!$event && closeCorrection()"
      [style]="{ width: '32rem' }" [breakpoints]="{ '640px': '95vw' }" [draggable]="false">
      @if (correctionOrder(); as order) {
        <p class="mt-0 text-surface-600 dark:text-surface-300">{{ ls.t().correction_intro }}</p>
        <p class="font-medium">{{ ls.translate('correction_order', { amount: order.amount, product: order.productName, date: (order.createdOn | friendlyDate) }) }}</p>
        <label for="correction-reason" class="block mb-2 font-medium">{{ ls.t().correction_reason }}</label>
        <textarea pTextarea id="correction-reason" [formControl]="correctionReason" [rows]="4" [autoResize]="true" maxlength="500"
          class="w-full" [attr.aria-invalid]="correctionReason.invalid && correctionReason.touched"
          aria-describedby="correction-reason-error"></textarea>
        @if (correctionReason.invalid && correctionReason.touched) {
          <small id="correction-reason-error" class="text-red-600 dark:text-red-400">{{ ls.t().correction_reason_required }}</small>
        }
      }
      <ng-template #footer>
        <p-button [label]="ls.t().cancel" [text]="true" (onClick)="closeCorrection()" />
        <p-button [label]="ls.t().correction_send" icon="pi pi-send" [loading]="sendingCorrection()" (onClick)="sendCorrection()" />
      </ng-template>
    </p-dialog>
  `,
  styles: ``,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class PersonalOrdersComponent {
  private orderService = inject(OrderService);
  private confirmationService = inject(ConfirmationService);
  private messageService = inject(MessageService);
  private authService = inject(AuthService);
  ls = inject(LanguageService);

  dt = viewChild<Table>('dt');
  spending = viewChild(MonthlySpendingComponent);

  orders = signal<OrderDto[]>([]);
  totalRecords = signal<number>(0);
  loading = signal<boolean>(false);
  /** The last load failed: the table shows an error with a retry instead of "no orders". */
  loadError = signal(false);
  deletingOrderId = signal<string | null>(null);

  /** The order the "Klopt niet" dialog is open for. */
  correctionOrder = signal<OrderDto | null>(null);
  sendingCorrection = signal(false);
  readonly correctionReason = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, Validators.maxLength(500), Validators.pattern(/\S/)]
  });

  openCorrection(order: OrderDto) {
    this.correctionReason.reset('');
    this.correctionOrder.set(order);
  }

  closeCorrection() {
    this.correctionOrder.set(null);
  }

  sendCorrection() {
    const order = this.correctionOrder();
    if (!order) return;
    if (this.correctionReason.invalid) {
      this.correctionReason.markAsTouched();
      return;
    }

    this.sendingCorrection.set(true);
    this.orderService.requestCorrection(order.id, this.correctionReason.value.trim())
      .pipe(finalize(() => this.sendingCorrection.set(false)))
      .subscribe({
        next: () => {
          this.messageService.add({ severity: 'success', summary: this.ls.t().success, detail: this.ls.t().correction_sent });
          this.orders.update(list => list.map(o => o.id === order.id ? { ...o, correctionStatus: 'Pending' } : o));
          this.closeCorrection();
        },
        error: (err) => {
          console.error('Failed to request a correction', err);
          const detail = err?.status === 409 && typeof err.error?.detail === 'string' ? err.error.detail : this.ls.t().error;
          this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail });
        }
      });
  }

  loadOrders(event: TableLazyLoadEvent) {
    this.loading.set(true);
    const skip = event.first ?? 0;
    const take = event.rows ?? 15;

    this.orderService.getPersonalOrders(skip, take)
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: (response) => {
          this.orders.set(response.items);
          this.totalRecords.set(response.totalCount);
          this.loadError.set(false);
        },
        error: (err) => {
          console.error('Failed to load personal orders', err);
          this.orders.set([]);
          this.loadError.set(true);
        }
      });
  }

  onDeleteClick(order: OrderDto) {
    this.confirmationService.confirm({
      message: this.ls.translate('confirm_delete_order', { product: order.productName }),
      header: this.ls.t().confirm_delete_title,
      icon: 'pi pi-exclamation-triangle',
      acceptButtonStyleClass: 'p-button-danger',
      accept: () => {
        this.deleteOrder(order.id);
      }
    });
  }

  private deleteOrder(id: string) {
    this.deletingOrderId.set(id);
    this.orderService.deleteOrder(id)
      .pipe(finalize(() => this.deletingOrderId.set(null)))
      .subscribe({
        next: () => {
          this.messageService.add({ severity: 'success', summary: this.ls.t().confirm, detail: this.ls.t().order_deleted });
          this.authService.refreshCurrentUser();
          this.refreshTable();
        },
        error: (err) => {
          console.error('Failed to delete order', err);
          this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().error });
        }
      });
  }

  refreshTable() {
    this.spending()?.load();
    const table = this.dt();
    if (table) {
      table.onLazyLoad.emit(table.createLazyLoadMetadata());
    }
  }
}
