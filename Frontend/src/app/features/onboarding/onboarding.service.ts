import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { OnboardingDto } from '../../core/models/onboarding.model';

@Injectable({ providedIn: 'root' })
export class OnboardingService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/v1/ApplicationUser/me/onboarding';

  get(): Observable<OnboardingDto> {
    return this.http.get<OnboardingDto>(this.baseUrl);
  }

  /** Hides the checklist on every device. */
  dismiss(): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/dismiss`, {});
  }
}
