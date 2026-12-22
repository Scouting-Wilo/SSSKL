import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Observable } from 'rxjs';
import {
  MonthlySpendingDto, OrderCorrectionDto, OrderCorrectionStatus, OrderDto, OrderInitializeDto, OrderPlacedDto, OrderSubmitDto,
  PaginatedOrderCorrections, PaginatedOrders
} from '../../../core/models/order.model';
import { CsvExportJob } from '../../../core/models/recalculation-job.model';

@Injectable({
  providedIn: 'root'
})
export class OrderService {
  private http = inject(HttpClient);
  private readonly API_URL = '/api/v1/Order';

  initialize(): Observable<OrderInitializeDto> {
    return this.http.get<OrderInitializeDto>(`${this.API_URL}/initialize`);
  }

  /**
   * Older APIs answer without a body (null). With an idempotency key, sending the same order again (e.g. after the
   * connection dropped) returns the first result instead of charging twice.
   */
  submit(order: OrderSubmitDto, idempotencyKey?: string): Observable<OrderPlacedDto | null> {
    const headers = idempotencyKey ? new HttpHeaders({ 'Idempotency-Key': idempotencyKey }) : undefined;
    return this.http.post<OrderPlacedDto | null>(this.API_URL, order, { headers });
  }

  /** Undoes orders that were just placed (see OrderPlacedDto.undoUntil). */
  undo(orderIds: string[]): Observable<void> {
    return this.http.post<void>(`${this.API_URL}/undo`, { orderIds });
  }

  /** What the signed-in user spent per month, oldest first, empty months included. */
  getMonthlySpending(months: number = 12): Observable<MonthlySpendingDto[]> {
    return this.http.get<MonthlySpendingDto[]>(`${this.API_URL}/personal/monthly`, { params: { months } });
  }

  getPersonalOrders(skip: number = 0, take: number = 15): Observable<PaginatedOrders> {
    return this.http.get<PaginatedOrders>(`${this.API_URL}/personal`, {
      params: { skip, take }
    });
  }

  getLatestOrders(): Observable<OrderDto[]> {
    return this.http.get<OrderDto[]>(`${this.API_URL}/latest`);
  }

  getOrders(skip: number = 0, take: number = 15): Observable<PaginatedOrders> {
    return this.http.get<PaginatedOrders>(this.API_URL, {
      params: { skip, take }
    });
  }

  deleteOrder(id: string): Observable<void> {
    return this.http.delete<void>(`${this.API_URL}/${id}`);
  }

  /** Asks an admin to take back one of your own orders that you can no longer delete. */
  requestCorrection(orderId: string, reason: string): Observable<OrderCorrectionDto> {
    return this.http.post<OrderCorrectionDto>(`${this.API_URL}/${orderId}/correction`, { reason });
  }

  /** Admins: correction requests, newest first (all statuses without a status). */
  getCorrections(status?: OrderCorrectionStatus, skip: number = 0, take: number = 15): Observable<PaginatedOrderCorrections> {
    const params: Record<string, string | number> = { skip, take };
    if (status) {
      params['status'] = status;
    }
    return this.http.get<PaginatedOrderCorrections>(`${this.API_URL}/corrections`, { params });
  }

  /** Admins: approving deletes and refunds the order. */
  resolveCorrection(id: string, approve: boolean, note?: string): Observable<void> {
    return this.http.post<void>(`${this.API_URL}/corrections/${id}/${approve ? 'approve' : 'reject'}`, { note: note || null });
  }

  /** Admins: `from`/`to` are club days (yyyy-MM-dd, both inclusive); null leaves that side open. */
  startCsvExport(from: string | null = null, to: string | null = null): Observable<CsvExportJob> {
    return this.http.post<CsvExportJob>(`${this.API_URL}/export/csv`, { from, to });
  }

  getCsvExportStatus(jobId: string): Observable<CsvExportJob> {
    return this.http.get<CsvExportJob>(`${this.API_URL}/export/csv/${jobId}`);
  }

  downloadCsvExport(jobId: string): Observable<Blob> {
    return this.http.get(`${this.API_URL}/export/csv/${jobId}/download`, { responseType: 'blob' });
  }
}
