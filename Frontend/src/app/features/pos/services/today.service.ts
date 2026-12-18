import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { TodayDto } from '../../../core/models/today.model';

@Injectable({ providedIn: 'root' })
export class TodayService {
  private readonly http = inject(HttpClient);

  get(): Observable<TodayDto> {
    return this.http.get<TodayDto>('/api/v1/today');
  }
}
