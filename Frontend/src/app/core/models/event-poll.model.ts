import { EventResponseUserDto } from './event.model';

/** Ja / Misschien / Nee (the API's EventPollAnswer). */
export type EventPollAnswer = 'Yes' | 'Maybe' | 'No';

export interface EventPollOptionDto {
  id: string;
  startDateTime: string;
  endDateTime?: string | null;
  yesCount: number;
  maybeCount: number;
  noCount: number;
  yesUsers: EventResponseUserDto[];
  maybeUsers: EventResponseUserDto[];
  noUsers: EventResponseUserDto[];
  /** The viewer's answer; null when they haven't answered this option. */
  userAnswer?: EventPollAnswer | null;
}

/** A date poll for planning an event (the API's EventPollDto). Times are UTC. */
export interface EventPollDto {
  id: string;
  title: string;
  /** Plain text. */
  description: string;
  creatorId: string;
  creatorName: string;
  creatorProfilePictureUrl?: string | null;
  createdOn: string;
  deadline?: string | null;
  requiredRoles: string[];
  isClosed: boolean;
  closedOn?: string | null;
  /** Closed or past the deadline: answers can't be changed. */
  votingClosed: boolean;
  chosenOptionId?: string | null;
  /** The event planned from the poll. */
  eventId?: string | null;
  /** The viewer may edit, close and delete it (the creator or an admin). */
  canManage: boolean;
  hasAnswered: boolean;
  respondentCount: number;
  /** By start. */
  options: EventPollOptionDto[];
}

export interface EventPollOptionSave {
  /** An existing option (keeps its answers); left out for a new one. */
  id?: string | null;
  startDateTime: string;
  endDateTime?: string | null;
}

export interface EventPollSave {
  title: string;
  description?: string | null;
  deadline?: string | null;
  requiredRoles: string[];
  options: EventPollOptionSave[];
}

/** The API's limits on the number of dates. */
export const POLL_MIN_OPTIONS = 2;
export const POLL_MAX_OPTIONS = 10;
