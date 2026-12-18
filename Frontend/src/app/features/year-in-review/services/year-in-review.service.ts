import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { YearInReviewDto, YearInReviewStatusDto } from '../../../core/models/year-in-review.model';

/** Roles that have a Jaaroverzicht (the API's User,Admin). */
export function hasYearInReview(roles: string[] | null | undefined): boolean {
  return !!roles && roles.some(r => r === 'User' || r === 'Admin');
}

@Injectable({ providedIn: 'root' })
export class YearInReviewService {
  private readonly http = inject(HttpClient);

  /** The last status the API gave; null until loaded (or for accounts without a Jaaroverzicht). */
  readonly status = signal<YearInReviewStatusDto | null>(null);

  getStatus(): Observable<YearInReviewStatusDto> {
    return this.http.get<YearInReviewStatusDto>('/api/v1/yearinreview').pipe(tap(status => this.status.set(status)));
  }

  /** Loads the status into {@link status}; failures leave it unavailable. */
  refreshStatus(): void {
    this.getStatus().subscribe({ error: () => this.status.set(null) });
  }

  clearStatus(): void {
    this.status.set(null);
  }

  /** A year in numbers; the current year is always open (the "Dit jaar" statistics). */
  getReview(year?: number | null): Observable<YearInReviewDto> {
    const options = year ? { params: { year: String(year) } } : {};
    return this.http.get<YearInReviewDto>('/api/v1/yearinreview/me', options);
  }
}
