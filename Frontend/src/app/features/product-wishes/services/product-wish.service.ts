import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import {
  ProductWishCreateDto,
  ProductWishDto,
  ProductWishListDto,
  ProductWishStatus,
} from '../../../core/models/product-wish.model';

@Injectable({ providedIn: 'root' })
export class ProductWishService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/v1/productwish';

  /** The wishes with this status, most votes first. */
  getAll(status: ProductWishStatus | 'all' = 'open'): Observable<ProductWishListDto> {
    return this.http.get<ProductWishListDto>(this.url, { params: { status } });
  }

  /** Adds a wish; it starts with your own vote. 409 when the same wish is already open. */
  create(dto: ProductWishCreateDto): Observable<ProductWishDto> {
    return this.http.post<ProductWishDto>(this.url, dto);
  }

  /** Adds or removes your vote and returns the wish. */
  toggleVote(id: string): Observable<ProductWishDto> {
    return this.http.post<ProductWishDto>(`${this.url}/${id}/vote`, null);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}`);
  }

  /** Admins: mark a wish as added, declined or open again. */
  setStatus(id: string, status: ProductWishStatus): Observable<ProductWishDto> {
    return this.http.put<ProductWishDto>(`${this.url}/${id}/status`, { status });
  }
}
