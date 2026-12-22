import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { PaymentRequestCreate, PaymentRequestOverview, PaymentRequestResult } from '../../../core/models/payment-request.model';
import { ApplicationUserDetailedDto } from '../../../core/models/application-user.model';

@Injectable({ providedIn: 'root' })
export class PaymentRequestService {
  private readonly http = inject(HttpClient);

  getOverview(): Observable<PaymentRequestOverview> {
    return this.http.get<PaymentRequestOverview>('/api/v1/paymentrequest');
  }

  send(request: PaymentRequestCreate): Observable<PaymentRequestResult> {
    return this.http.post<PaymentRequestResult>('/api/v1/paymentrequest', request);
  }

  /** Any common notation; the API stores it as +31612345678. An empty string clears it. */
  setPhoneNumber(userId: string, phoneNumber: string): Observable<ApplicationUserDetailedDto> {
    return this.http.put<ApplicationUserDetailedDto>(`/api/v1/applicationuser/${encodeURIComponent(userId)}/phonenumber`, { phoneNumber });
  }
}
