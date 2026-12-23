import { BirthdayMemberDto } from '../services/birthday.service';
import { EventDto } from './event.model';
import { EventPollDto } from './event-poll.model';

/** The "Vandaag" strip (GET /api/v1/today). */
export interface TodayDto {
  /** Today in the club's time zone, yyyy-MM-dd. */
  date: string;
  /** Events that still run today, by start. */
  events: EventDto[];
  /** Date polls the user hasn't answered, soonest deadline first (at most 3). */
  openPolls: EventPollDto[];
  /** Members whose birthday is today (missing from older APIs). */
  birthdays?: BirthdayMemberDto[];
}
