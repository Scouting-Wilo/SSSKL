import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

/** A device that gets the user's push notifications: the mobile app or a browser. */
export interface UserDevice {
  id: string;
  kind: 'App' | 'Browser';
  /** Android or iOS for the app; Chrome, Edge, Firefox, Safari or Browser for a browser. */
  platform: string;
  createdOn: string;
  lastSeenOn: string;
}

@Injectable({ providedIn: 'root' })
export class DevicesService {
  private readonly http = inject(HttpClient);

  getDevices(): Observable<UserDevice[]> {
    return this.http.get<UserDevice[]>('/api/v1/notifications/devices');
  }

  removeDevice(id: string): Observable<void> {
    return this.http.delete<void>(`/api/v1/notifications/devices/${id}`);
  }

  /** Ends every session of the user, this one included, and forgets all their push devices. */
  signOutEverywhere(): Observable<void> {
    return this.http.post<void>('/api/v1/applicationuser/me/sign-out-everywhere', {});
  }
}
