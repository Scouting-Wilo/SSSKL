import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

/** The notification types a user can turn push off for (General always pushes). */
export type NotificationType =
  | 'Orders'
  | 'LowBalance'
  | 'SaldoTransfers'
  | 'MonthlyStatement'
  | 'NewEvents'
  | 'EventReminders'
  | 'EventPolls'
  | 'Reactions'
  | 'Quotes'
  | 'Achievements'
  | 'LowStock'
  | 'AdminAlerts';

export interface NotificationPreference {
  type: NotificationType;
  pushEnabled: boolean;
}

/** Per-type push choices; they apply to web push and the mobile app. */
@Injectable({ providedIn: 'root' })
export class NotificationPreferencesService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/v1/notifications/preferences';

  get(): Observable<NotificationPreference[]> {
    return this.http.get<NotificationPreference[]>(this.url);
  }

  /** Sends only the changed types; returns all preferences. */
  update(preferences: NotificationPreference[]): Observable<NotificationPreference[]> {
    return this.http.put<NotificationPreference[]>(this.url, preferences);
  }
}
