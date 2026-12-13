import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Observable } from 'rxjs';
import {
  PaginatedSaldoTransfers,
  SaldoTransferCreateDto,
  SaldoTransferDto,
  SaldoTransferRecipientDto,
} from '../../../core/models/saldo-transfer.model';

@Injectable({ providedIn: 'root' })
export class SaldoTransferService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/v1/saldotransfer';

  /** The transfers you sent or received, newest first. */
  getPersonal(skip = 0, take = 15): Observable<PaginatedSaldoTransfers> {
    return this.http.get<PaginatedSaldoTransfers>(this.url, { params: { skip, take } });
  }

  /** Who you can send saldo to (members, not yourself), by name. */
  getRecipients(): Observable<SaldoTransferRecipientDto[]> {
    return this.http.get<SaldoTransferRecipientDto[]>(`${this.url}/recipients`);
  }

  /**
   * Sends saldo; 409 when your saldo isn't enough. Send the same idempotency key when retrying the same transfer,
   * so it is never booked twice.
   */
  send(dto: SaldoTransferCreateDto, idempotencyKey: string): Observable<SaldoTransferDto> {
    return this.http.post<SaldoTransferDto>(this.url, dto, {
      headers: new HttpHeaders({ 'Idempotency-Key': idempotencyKey }),
    });
  }
}
