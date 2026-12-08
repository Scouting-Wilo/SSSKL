import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { AuditQuery, PaginatedAuditEntries } from '../../../core/models/audit.model';

@Injectable({
  providedIn: 'root'
})
export class AuditService {
  private readonly http = inject(HttpClient);

  getEntries(query: AuditQuery): Observable<PaginatedAuditEntries> {
    let params = new HttpParams().set('skip', query.skip).set('take', query.take);
    if (query.category) params = params.set('category', query.category);
    if (query.userId) params = params.set('userId', query.userId);
    if (query.from) params = params.set('from', query.from);
    if (query.to) params = params.set('to', query.to);
    return this.http.get<PaginatedAuditEntries>('/api/v1/audit', { params });
  }
}
