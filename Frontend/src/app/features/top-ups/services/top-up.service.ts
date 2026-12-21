import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { TopUpInstructionsDto } from '../../../core/models/saldo-history.model';
import { PaginatedTopUps, TopUpDto, TopUpCreateDto, MemberChargeDto, MemberChargePreviewDto, MemberChargeResultDto } from '../../../core/models/top-up.model';

@Injectable({
  providedIn: 'root'
})
export class TopUpService {
  private http = inject(HttpClient);
  private readonly API_URL = '/api/v1/TopUp';

  getPersonalTopUps(skip: number = 0, take: number = 15): Observable<PaginatedTopUps> {
    return this.http.get<PaginatedTopUps>(`${this.API_URL}/personal`, {
      params: { skip, take }
    });
  }

  /** How to top up, as admins set it in the global settings. */
  getInstructions(): Observable<TopUpInstructionsDto> {
    return this.http.get<TopUpInstructionsDto>(`${this.API_URL}/instructions`);
  }

  getTopUps(skip: number = 0, take: number = 15): Observable<PaginatedTopUps> {
    return this.http.get<PaginatedTopUps>(this.API_URL, {
      params: { skip, take }
    });
  }

  createTopUp(dto: TopUpCreateDto): Observable<TopUpDto> {
    return this.http.post<TopUpDto>(this.API_URL, dto);
  }

  deleteTopUp(id: string): Observable<void> {
    return this.http.delete<void>(`${this.API_URL}/${id}`);
  }

  /** Who would be charged and who goes below the minimum saldo; changes nothing. */
  previewCharge(dto: MemberChargeDto): Observable<MemberChargePreviewDto> {
    return this.http.post<MemberChargePreviewDto>(`${this.API_URL}/charge/preview`, dto);
  }

  /** Charges the amount to every member at once; 409 when someone goes below the minimum without allowBelowMinimum. */
  charge(dto: MemberChargeDto): Observable<MemberChargeResultDto> {
    return this.http.post<MemberChargeResultDto>(`${this.API_URL}/charge`, dto);
  }
}
