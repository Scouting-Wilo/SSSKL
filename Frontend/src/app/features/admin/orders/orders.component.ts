import { Component, ChangeDetectionStrategy, inject, signal, computed, OnDestroy } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { CurrencyPipe, DOCUMENT } from '@angular/common';
import { TableModule } from '@openng/optimus-ui/table';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { ConfirmDialogModule } from '@openng/optimus-ui/confirmdialog';
import { DialogModule } from '@openng/optimus-ui/dialog';
import { DatePickerModule } from '@openng/optimus-ui/datepicker';
import { MessageService, ConfirmationService } from '@openng/optimus-ui/api';
import { catchError, finalize, interval, of, Subscription, switchMap, takeWhile } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { OrderService } from '../../orders/services/order.service';
import { OrderDto } from '../../../core/models/order.model';
import { LanguageService } from '../../../core/services/language.service';
import { AuthService } from '../../../core/auth/auth.service';
import { CsvExportJob } from '../../../core/models/recalculation-job.model';
import { OrderCorrectionsComponent } from './order-corrections.component';
import { FriendlyDatePipe } from '../../../shared/pipes/friendly-date.pipe';
import { FilterChipOption, FilterChipsComponent } from '../../../shared/components/filter-chips/filter-chips.component';
import { ExportPeriodPreset, presetPeriod, toIsoDate } from './export-period';

const CSV_EXPORT_POLL_INTERVAL_MS = 3000;

@Component({
  selector: 'app-admin-orders',
  standalone: true,
  imports: [
    FriendlyDatePipe,
    CurrencyPipe,
    TableModule,
    ButtonModule,
    CardModule,
    ConfirmDialogModule,
    DialogModule,
    DatePickerModule,
    ReactiveFormsModule,
    FilterChipsComponent,
    OrderCorrectionsComponent
  ],
  template: `
    <div class="flex flex-wrap justify-between items-center gap-2 mb-4">
      <h1 class="text-2xl font-bold m-0 text-surface-900 dark:text-surface-0">{{ ls.t().admin_orders }}</h1>
      <div class="flex gap-2">
        <p-button [label]="ls.t().export_csv" icon="pi pi-download" (onClick)="openExportDialog()" [loading]="exporting()" severity="secondary" [rounded]="true"></p-button>
        <p-button icon="pi pi-refresh" [rounded]="true" (onClick)="loadOrders()" [ariaLabel]="ls.t().refresh"></p-button>
      </div>
    </div>
    <p-confirm-dialog></p-confirm-dialog>
    <p-dialog [header]="ls.t().export_csv_title" [(visible)]="exportDialogVisible" [modal]="true"
      [style]="{width: '560px'}" [breakpoints]="{'768px': '92vw'}">
      <form [formGroup]="exportForm" (ngSubmit)="startExport()" class="flex flex-col gap-4 mt-1">
        <p class="m-0 text-surface-600 dark:text-surface-300">{{ ls.t().export_csv_intro }}</p>
        <app-filter-chips [options]="exportPresetOptions()" [label]="ls.t().export_csv_period"
          [value]="exportPreset()" (valueChange)="applyExportPreset($event)" />
        <div class="grid grid-cols-1 sm:grid-cols-2 gap-4">
          <div class="flex flex-col gap-2">
            <label for="export-from">{{ ls.t().export_csv_from }}</label>
            <p-datepicker inputId="export-from" formControlName="from" dateFormat="dd-mm-yy" [showIcon]="true" [showButtonBar]="true"
              [maxDate]="exportForm.controls.to.value" (onSelect)="exportPreset.set('custom')" (onClear)="exportPreset.set('custom')"
              [placeholder]="ls.t().export_csv_no_start" class="w-full" appendTo="body"></p-datepicker>
          </div>
          <div class="flex flex-col gap-2">
            <label for="export-to">{{ ls.t().export_csv_to }}</label>
            <p-datepicker inputId="export-to" formControlName="to" dateFormat="dd-mm-yy" [showIcon]="true" [showButtonBar]="true"
              [minDate]="exportForm.controls.from.value" (onSelect)="exportPreset.set('custom')" (onClear)="exportPreset.set('custom')"
              [placeholder]="ls.t().export_csv_no_end" class="w-full" appendTo="body"></p-datepicker>
          </div>
        </div>
        @if (exportRangeInvalid()) {
          <p class="m-0 text-red-600 dark:text-red-400" role="alert">{{ ls.t().export_csv_range_invalid }}</p>
        } @else {
          <p class="m-0 text-sm text-surface-500 dark:text-surface-400">{{ ls.t().export_csv_hint }}</p>
        }
      </form>
      <ng-template #footer>
        <p-button [label]="ls.t().cancel" icon="pi pi-times" [text]="true" severity="secondary" (onClick)="exportDialogVisible.set(false)"></p-button>
        <p-button [label]="ls.t().export_csv_start" icon="pi pi-download" (onClick)="startExport()" [disabled]="exportRangeInvalid()"></p-button>
      </ng-template>
    </p-dialog>
    <app-order-corrections class="block mb-4" (resolved)="onCorrectionResolved()" />
    <p-card>
      <p-table class="responsive-stack-table" 
        stripedRows
        [value]="orders()" 
        [loading]="loading()" 
        [paginator]="true" 
        [rows]="15" 
        [totalRecords]="totalRecords()"
        [lazy]="true" 
        (onLazyLoad)="onLazyLoad($event)"

        [showCurrentPageReport]="true"
        [currentPageReportTemplate]="ls.t().showing_orders_report_no_total"
        [rowsPerPageOptions]="[10, 15, 25, 50]">
        <ng-template #header>
          <tr>
            <th>{{ ls.t().date }}</th>
            <th>{{ ls.t().user }}</th>
            <th>{{ ls.t().product }}</th>
            <th>{{ ls.t().amount }}</th>
            <th>{{ ls.t().price }}</th>
            <th class="w-32">{{ ls.t().actions }}</th>
          </tr>
        </ng-template>
        <ng-template #body let-order>
          <tr>
            <td [attr.data-label]="ls.t().date">{{ order.createdOn | friendlyDate }}</td>
            <td [attr.data-label]="ls.t().user">{{ order.userFullName }}</td>
            <td [attr.data-label]="ls.t().product">{{ order.productName }}</td>
            <td [attr.data-label]="ls.t().amount">{{ order.amount }}</td>
            <td [attr.data-label]="ls.t().price">{{ order.paid | currency:'EUR' }}</td>
            <td [attr.data-label]="ls.t().actions">
              <div class="flex gap-2">
                <p-button icon="pi pi-trash" [rounded]="true" [text]="true" severity="danger" (onClick)="confirmDelete(order)" [loading]="deletingOrderId() === order.id" [ariaLabel]="ls.t().delete"></p-button>
              </div>
            </td>
          </tr>
        </ng-template>
        <ng-template #emptymessage>
          <tr>
            <td colspan="6" class="text-center p-4 text-surface-500">{{ ls.t().no_orders }}</td>
          </tr>
        </ng-template>
      </p-table>
    </p-card>
  `,
  styles: ``,
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [ConfirmationService]
})
export default class OrdersComponent implements OnDestroy {
  private readonly orderService = inject(OrderService);
  private readonly messageService = inject(MessageService);
  private readonly confirmationService = inject(ConfirmationService);
  private readonly document = inject(DOCUMENT);
  private readonly authService = inject(AuthService);
  ls = inject(LanguageService);

  orders = signal<OrderDto[]>([]);
  totalRecords = signal<number>(0);
  loading = signal<boolean>(false);
  deletingOrderId = signal<string | null>(null);
  exporting = signal<boolean>(false);
  exportDialogVisible = signal<boolean>(false);
  exportPreset = signal<ExportPeriodPreset>('thisMonth');
  readonly exportForm = new FormGroup({
    from: new FormControl<Date | null>(null),
    to: new FormControl<Date | null>(null)
  });
  private readonly exportFormValue = toSignal(this.exportForm.valueChanges, { initialValue: this.exportForm.value });
  /** The end lies before the start (the pickers' min/max can't stop a typed or cleared date). */
  readonly exportRangeInvalid = computed(() => {
    const { from, to } = this.exportFormValue();
    return !!from && !!to && to.getTime() < from.getTime();
  });
  readonly exportPresetOptions = computed<FilterChipOption<ExportPeriodPreset>[]>(() => {
    const t = this.ls.t();
    return [
      { value: 'thisMonth', label: t.export_csv_this_month },
      { value: 'lastMonth', label: t.export_csv_last_month },
      { value: 'thisYear', label: t.export_csv_this_year },
      { value: 'all', label: t.export_csv_all }
    ];
  });
  private csvExportPollSubscription: Subscription | null = null;

  skip = 0;
  take = 15;


  ngOnDestroy(): void {
    this.csvExportPollSubscription?.unsubscribe();
  }

  loadOrders(): void {
    this.loading.set(true);
    this.orderService.getOrders(this.skip, this.take).subscribe({
      next: (data) => {
        this.orders.set(data.items);
        this.totalRecords.set(data.totalCount);
        this.loading.set(false);
      },
      error: () => {
        this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().load_failed });
        this.loading.set(false);
      }
    });
  }

  /** An approved correction deleted and refunded an order. */
  onCorrectionResolved(): void {
    this.loadOrders();
    this.authService.refreshCurrentUser();
  }

  onLazyLoad(event: any): void {
    this.skip = event.first || 0;
    this.take = event.rows || 15;
    this.loadOrders();
  }

  confirmDelete(order: OrderDto): void {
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

  deleteOrder(id: string): void {
    this.deletingOrderId.set(id);
    this.orderService.deleteOrder(id)
      .pipe(finalize(() => this.deletingOrderId.set(null)))
      .subscribe({
        next: () => {
          this.messageService.add({ severity: 'success', summary: this.ls.t().success, detail: this.ls.t().order_deleted });
          this.authService.refreshCurrentUser();
          this.loadOrders();
        },
        error: () => {
          this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().delete_failed });
        }
      });
  }

  /** Opens the export dialog on this month. */
  openExportDialog(): void {
    this.applyExportPreset('thisMonth');
    this.exportDialogVisible.set(true);
  }

  /** A preset fills both dates; picking a date by hand turns the chips off (`custom`). */
  applyExportPreset(preset: ExportPeriodPreset): void {
    this.exportPreset.set(preset);
    if (preset !== 'custom') {
      this.exportForm.setValue(presetPeriod(preset, new Date()));
    }
  }

  startExport(): void {
    if (this.exportRangeInvalid()) {
      return;
    }
    const { from, to } = this.exportForm.getRawValue();
    this.exportDialogVisible.set(false);
    this.executeExport(toIsoDate(from), toIsoDate(to));
  }

  private executeExport(from: string | null = null, to: string | null = null): void {
    this.exporting.set(true);
    this.orderService.startCsvExport(from, to)
      .pipe(
        catchError((err: HttpErrorResponse) => {
          if (err.status === 409 && err.error) {
            return of(err.error as CsvExportJob);
          }
          throw err;
        })
      )
      .subscribe({
        next: (job) => {
          this.messageService.add({ 
            severity: job.status === 'Completed' ? 'success' : 'info',
            summary: this.ls.t().success, 
            detail: job.status === 'Completed'
              ? this.ls.t().csv_export_ready
              : this.ls.t().csv_export_started
          });

          if (job.status === 'Completed') {
            this.downloadCsv(job);
          } else {
            this.pollCsvExportStatus(job.id);
          }
        },
        error: () => {
          this.exporting.set(false);
          this.messageService.add({ 
            severity: 'error', 
            summary: this.ls.t().error, 
            detail: this.ls.t().csv_export_failed
          });
        }
      });
  }

  private pollCsvExportStatus(jobId: string): void {
    this.csvExportPollSubscription?.unsubscribe();
    this.csvExportPollSubscription = interval(CSV_EXPORT_POLL_INTERVAL_MS)
      .pipe(
        switchMap(() => this.orderService.getCsvExportStatus(jobId)),
        takeWhile((job) => job.status === 'Pending' || job.status === 'Running', true)
      )
      .subscribe({
        next: (job) => {
          if (job.status === 'Completed') {
            this.downloadCsv(job);
          } else if (job.status === 'Failed') {
            this.exporting.set(false);
            this.messageService.add({
              severity: 'error',
              summary: this.ls.t().error,
              detail: job.errorMessage || this.ls.t().csv_export_failed
            });
          }
        },
        error: () => {
          this.exporting.set(false);
          this.messageService.add({
            severity: 'error',
            summary: this.ls.t().error,
            detail: this.ls.t().csv_export_failed
          });
        }
      });
  }

  private downloadCsv(job: CsvExportJob): void {
    this.orderService.downloadCsvExport(job.id)
      .pipe(finalize(() => this.exporting.set(false)))
      .subscribe({
        next: (blob) => {
          const url = window.URL.createObjectURL(blob);
          const a = this.document.createElement('a');
          a.href = url;
          a.download = job.fileName || `Orders_Export_${new Date().toISOString().split('T')[0]}.csv`;
          this.document.body.appendChild(a);
          a.click();
          this.document.body.removeChild(a);
          window.URL.revokeObjectURL(url);

          this.messageService.add({
            severity: 'success',
            summary: this.ls.t().success,
            detail: this.ls.t().csv_export_ready
          });
        },
        error: () => {
          this.messageService.add({
            severity: 'error',
            summary: this.ls.t().error,
            detail: this.ls.t().csv_export_failed
          });
        }
      });
  }
}
