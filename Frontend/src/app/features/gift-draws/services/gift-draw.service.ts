import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { GiftDrawDto, GiftDrawMemberDto, GiftDrawSaveDto } from '../../../core/models/gift-draw.model';

@Injectable({ providedIn: 'root' })
export class GiftDrawService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/v1/giftdraw';

  getAll(): Observable<GiftDrawDto[]> {
    return this.http.get<GiftDrawDto[]>(this.url);
  }

  get(id: string): Observable<GiftDrawDto> {
    return this.http.get<GiftDrawDto>(`${this.url}/${id}`);
  }

  /** The members who can take part, by name. */
  getMembers(): Observable<GiftDrawMemberDto[]> {
    return this.http.get<GiftDrawMemberDto[]>(`${this.url}/members`);
  }

  create(dto: GiftDrawSaveDto): Observable<GiftDrawDto> {
    return this.http.post<GiftDrawDto>(this.url, dto);
  }

  update(id: string, dto: GiftDrawSaveDto): Observable<GiftDrawDto> {
    return this.http.put<GiftDrawDto>(`${this.url}/${id}`, dto);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}`);
  }

  join(id: string): Observable<GiftDrawDto> {
    return this.http.post<GiftDrawDto>(`${this.url}/${id}/join`, null);
  }

  leave(id: string): Observable<GiftDrawDto> {
    return this.http.delete<GiftDrawDto>(`${this.url}/${id}/join`);
  }

  /** The organiser adds a member. */
  addParticipant(id: string, userId: string): Observable<GiftDrawDto> {
    return this.http.post<GiftDrawDto>(`${this.url}/${id}/participants`, { userId });
  }

  removeParticipant(id: string, userId: string): Observable<GiftDrawDto> {
    return this.http.delete<GiftDrawDto>(`${this.url}/${id}/participants/${encodeURIComponent(userId)}`);
  }

  setWishlist(id: string, wishlist: string | null): Observable<GiftDrawDto> {
    return this.http.put<GiftDrawDto>(`${this.url}/${id}/wishlist`, { wishlist });
  }

  draw(id: string): Observable<GiftDrawDto> {
    return this.http.post<GiftDrawDto>(`${this.url}/${id}/draw`, null);
  }

  /** Undoes the draw, so members can join or leave before drawing again. */
  reset(id: string): Observable<GiftDrawDto> {
    return this.http.delete<GiftDrawDto>(`${this.url}/${id}/draw`);
  }
}
