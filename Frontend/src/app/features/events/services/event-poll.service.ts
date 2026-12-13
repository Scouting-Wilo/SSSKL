import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { PaginationObject } from '../../../core/models/event.model';
import { EventPollAnswer, EventPollDto, EventPollSave } from '../../../core/models/event-poll.model';

/** Date polls for planning events (members only). */
@Injectable({ providedIn: 'root' })
export class EventPollService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = '/api/v1/EventPolls';

  /** The polls you may answer: open ones first, then newest first. */
  getPolls(skip = 0, take = 20): Observable<PaginationObject<EventPollDto>> {
    return this.http.get<PaginationObject<EventPollDto>>(this.apiUrl, { params: { skip, take } });
  }

  getPoll(id: string): Observable<EventPollDto> {
    return this.http.get<EventPollDto>(`${this.apiUrl}/${id}`);
  }

  createPoll(poll: EventPollSave): Observable<EventPollDto> {
    return this.http.post<EventPollDto>(this.apiUrl, poll);
  }

  updatePoll(id: string, poll: EventPollSave): Observable<EventPollDto> {
    return this.http.put<EventPollDto>(`${this.apiUrl}/${id}`, poll);
  }

  deletePoll(id: string): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/${id}`);
  }

  /** Sets your answer for one date; returns the poll as it is now. */
  answer(id: string, optionId: string, answer: EventPollAnswer): Observable<EventPollDto> {
    return this.http.put<EventPollDto>(`${this.apiUrl}/${id}/options/${optionId}/answer`, { answer });
  }

  /** Closes the poll on the picked date (its creator or an admin). */
  close(id: string, optionId: string): Observable<EventPollDto> {
    return this.http.post<EventPollDto>(`${this.apiUrl}/${id}/close`, { optionId });
  }
}
