import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

/** A birthday without a year; both null when the member didn't add one. */
export interface BirthdayDto {
  day: number | null;
  month: number | null;
}

/** A member whose birthday is today. */
export interface BirthdayMemberDto {
  userId: string;
  name: string;
  profilePictureUrl: string | null;
}

@Injectable({ providedIn: 'root' })
export class BirthdayService {
  private readonly http = inject(HttpClient);

  get(): Observable<BirthdayDto> {
    return this.http.get<BirthdayDto>('/api/v1/applicationuser/me/birthday');
  }

  /** Sets the birthday, or clears it with both null. */
  set(dto: BirthdayDto): Observable<BirthdayDto> {
    return this.http.put<BirthdayDto>('/api/v1/applicationuser/me/birthday', dto);
  }

  /** Anonymous: first names of today's birthdays, for the live display. */
  greetings(): Observable<{ firstName: string }[]> {
    return this.http.get<{ firstName: string }[]>('/api/v1/today/birthdays');
  }
}

/** How many days a month can have (29 for February, which a birthday may fall on). */
export function daysInMonth(month: number): number {
  return new Date(Date.UTC(2024, month, 0)).getUTCDate();
}

/** "Sanne", "Sanne en Bram", "Sanne, Bram en Lotte". */
export function joinNames(names: string[]): string {
  return names.length <= 1 ? (names[0] ?? '') : `${names.slice(0, -1).join(', ')} en ${names[names.length - 1]}`;
}
