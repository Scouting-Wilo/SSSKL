import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { SaldoHistoryDto, SaldoHistoryFilter } from '../../../core/models/saldo-history.model';

@Injectable({ providedIn: 'root' })
export class SaldoHistoryService {
  private readonly http = inject(HttpClient);

  /** Everything that changed your saldo, newest first. */
  get(skip: number, take: number, filter: SaldoHistoryFilter = 'all'): Observable<SaldoHistoryDto> {
    return this.http.get<SaldoHistoryDto>('/api/v1/saldohistory', { params: { skip, take, filter } });
  }
}
