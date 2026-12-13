import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { SearchResultsDto } from '../../core/models/search.model';

/** The API's minimum: shorter queries return nothing. */
export const MIN_SEARCH_LENGTH = 2;

@Injectable({ providedIn: 'root' })
export class SiteSearchService {
  private readonly http = inject(HttpClient);

  search(query: string, take = 5): Observable<SearchResultsDto> {
    return this.http.get<SearchResultsDto>('/api/v1/search', { params: { q: query, take: String(take) } });
  }
}
