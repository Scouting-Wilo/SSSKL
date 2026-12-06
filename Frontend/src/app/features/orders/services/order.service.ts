import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { MonthlySpendingDto, OrderDto, OrderInitializeDto, OrderPlacedDto, OrderSubmitDto, PaginatedOrders } from '../../../core/models/order.model';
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

  /** Older APIs answer without a body (null). */
  submit(order: OrderSubmitDto): Observable<OrderPlacedDto | null> {
    return this.http.post<OrderPlacedDto | null>(this.API_URL, order);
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

  startCsvExport(): Observable<CsvExportJob> {
    return this.http.post<CsvExportJob>(`${this.API_URL}/export/csv`, {});
  }

  getCsvExportStatus(jobId: string): Observable<CsvExportJob> {
    return this.http.get<CsvExportJob>(`${this.API_URL}/export/csv/${jobId}`);
  }

  downloadCsvExport(jobId: string): Observable<Blob> {
    return this.http.get(`${this.API_URL}/export/csv/${jobId}/download`, { responseType: 'blob' });
  }
}
