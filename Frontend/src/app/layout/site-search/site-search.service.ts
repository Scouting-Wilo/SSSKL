import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable } from 'rxjs';
import { SearchResultsDto } from '../../core/models/search.model';

/** The API's minimum: shorter queries return nothing. */
export const MIN_SEARCH_LENGTH = 2;

@Injectable({ providedIn: 'root' })
export class SiteSearchService {
  /** Bumped by other pages (the phone Meer page's search bar) to open the header's search dialog. */
  readonly openRequests = signal(0);

  requestOpen(): void {
    this.openRequests.update(n => n + 1);
  }

  private readonly http = inject(HttpClient);

  search(query: string, take = 5): Observable<SearchResultsDto> {
    return this.http.get<SearchResultsDto>('/api/v1/search', { params: { q: query, take: String(take) } });
  }
}
