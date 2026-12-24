import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { from, Observable, switchMap } from 'rxjs';
import {
  CalendarFeedDto,
  EventAnswer,
  EventBringItemDto,
  EventBringListDto,
  EventDto,
  EventPhotoDto,
  EventPhotoListDto,
  EventResponseStatus,
  PaginationObject,
} from '../../../core/models/event.model';
import { fileToBase64 } from '../../../shared/utils/file-to-base64';

/** A place from the event form's location search (the API's PlaceDto). */
export interface PlaceDto {
  name: string;
  address?: string | null;
  latitude: number;
  longitude: number;
}

@Injectable({
  providedIn: 'root'
})
export class EventService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = '/api/v1/Events';

  getEvents(skip: number = 0, take: number = 15, futureOnly: boolean = true): Observable<PaginationObject<EventDto>> {
    return this.http.get<PaginationObject<EventDto>>(this.apiUrl, {
      params: { skip, take, futureOnly }
    });
  }

  getPublicEvents(skip: number = 0, take: number = 15, futureOnly: boolean = true, requiredRole?: string): Observable<PaginationObject<EventDto>> {
    const params: any = { skip, take, futureOnly };
    if (requiredRole) params.requiredRole = requiredRole;
    return this.http.get<PaginationObject<EventDto>>(`${this.apiUrl}/public`, { params });
  }

  /** The API path of the event's .ics file ("add to calendar"); it needs no sign-in. */
  calendarPath(id: string): string {
    return `${this.apiUrl}/${id}/calendar`;
  }

  /** The location search of the event form (Google Places on the server); empty below 3 characters. */
  searchPlaces(query: string): Observable<PlaceDto[]> {
    return this.http.get<PlaceDto[]>(`${this.apiUrl}/places`, { params: { query } });
  }

  getEvent(id: string): Observable<EventDto> {
    return this.http.get<EventDto>(`${this.apiUrl}/${id}`);
  }

  createEvent(formData: FormData): Observable<EventDto> {
    return this.http.post<EventDto>(this.apiUrl, formData);
  }

  updateEvent(id: string, formData: FormData): Observable<void> {
    return this.http.post<void>(`${this.apiUrl}/${id}`, formData);
  }

  updateEventImage(id: string, file: File): Observable<void> {
    const fileName = file.name || 'event-image';
    const contentType = file.type || 'application/octet-stream';

    return from(fileToBase64(file)).pipe(
      switchMap(base64Content =>
        this.http.post<void>(`${this.apiUrl}/${id}/image`, {
          fileName,
          contentType,
          base64Content
        })
      )
    );
  }

  deleteEvent(id: string): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/${id}`);
  }

  /** The signed-in user's calendar feed (created on first use). */
  getCalendarFeed(): Observable<CalendarFeedDto> {
    return this.http.get<CalendarFeedDto>(`${this.apiUrl}/calendar/feed`);
  }

  /** Replaces the calendar feed URL; the old one stops working. */
  resetCalendarFeed(): Observable<CalendarFeedDto> {
    return this.http.post<CalendarFeedDto>(`${this.apiUrl}/calendar/feed/reset`, {});
  }

  rsvp(id: string, status: EventResponseStatus): Observable<void> {
    return this.http.post<void>(`${this.apiUrl}/${id}/rsvp`, { status });
  }

  /** Ja, Misschien or Nee with an optional note; answers with the event as the user sees it. */
  answer(id: string, answer: EventAnswer, note: string | null): Observable<EventDto> {
    return this.http.put<EventDto>(`${this.apiUrl}/${id}/answer`, { answer, note });
  }

  getBringList(id: string): Observable<EventBringListDto> {
    return this.http.get<EventBringListDto>(`${this.apiUrl}/${id}/bringlist`);
  }

  addBringItem(id: string, name: string): Observable<EventBringItemDto> {
    return this.http.post<EventBringItemDto>(`${this.apiUrl}/${id}/bringlist`, { name });
  }

  deleteBringItem(id: string, itemId: string): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/${id}/bringlist/${itemId}`);
  }

  /** Claim (true: "ik neem het mee") or free an item. */
  claimBringItem(id: string, itemId: string, claim: boolean): Observable<EventBringItemDto> {
    const url = `${this.apiUrl}/${id}/bringlist/${itemId}/claim`;
    return claim ? this.http.post<EventBringItemDto>(url, {}) : this.http.delete<EventBringItemDto>(url);
  }

  getPhotos(id: string): Observable<EventPhotoListDto> {
    return this.http.get<EventPhotoListDto>(`${this.apiUrl}/${id}/photos`);
  }

  /** Sent as base64 JSON like the event image (see `fileToBase64`); the API re-encodes it. */
  addPhoto(id: string, file: File): Observable<EventPhotoDto> {
    return from(fileToBase64(file)).pipe(
      switchMap(base64Content =>
        this.http.post<EventPhotoDto>(`${this.apiUrl}/${id}/photos`, {
          fileName: file.name || 'photo',
          contentType: file.type || 'application/octet-stream',
          base64Content
        })
      )
    );
  }

  /** Every photo in one zip (the API streams it; 404 when there are none). */
  downloadPhotos(id: string): Observable<Blob> {
    return this.http.get(`${this.apiUrl}/${id}/photos/archive`, { responseType: 'blob' });
  }

  deletePhoto(id: string, photoId: string): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/${id}/photos/${photoId}`);
  }
}
