export enum EventResponseStatus {
  Accepted = 'Accepted',
  Declined = 'Declined'
}

export interface EventResponseUserDto {
  userId: string;
  userName: string;
  profilePictureUrl?: string | null;
  /** The note they gave with their answer; null: none. */
  note?: string | null;
}

/** An answer through PUT events/{id}/answer: "Misschien" is not in the v1 enum. */
export type EventAnswer = 'yes' | 'maybe' | 'no';

/** Something on an event's "wie neemt wat mee" list. */
export interface EventBringItemDto {
  id: string;
  name: string;
  /** Who brings it; null: still open. */
  claimedBy?: EventResponseUserDto | null;
}

export interface EventBringListDto {
  items: EventBringItemDto[];
  /** Organisers and admins add and remove items. */
  canManage: boolean;
}

/** A photo a member added to an event; the files are served by the API (`resolveApiUrl`). */
export interface EventPhotoDto {
  id: string;
  imageUrl: string;
  thumbnailUrl: string;
  uploadedById: string;
  uploadedByName: string;
  createdOn: string;
  /** The uploader, the organiser and admins remove a photo. */
  canDelete: boolean;
}

export interface EventPhotoListDto {
  items: EventPhotoDto[];
  /** Members (and admins) who may see the event add photos. */
  canUpload: boolean;
  maxPhotos: number;
}

export interface EventCreateDto {
  title: string;
  description: string;
  startDateTime: string;
  endDateTime: string;
  locationName?: string;
  latitude?: number;
  longitude?: number;
  requiredRoles?: string[];
  organiserIds?: string[];
}

export interface EventDto {
  id: string;
  title: string;
  description: string;
  imageUrl?: string | null;
  startDateTime: string;
  endDateTime: string;
  creatorName: string;
  creatorProfilePictureUrl?: string;
  creatorId: string;
  createdOn: string;
  acceptedUsers: EventResponseUserDto[];
  declinedUsers: EventResponseUserDto[];
  /** "Misschien" (missing from older API versions). */
  maybeUsers?: EventResponseUserDto[];
  userResponse?: EventResponseStatus | null;
  /** The user's answer including "maybe" (missing from older API versions). */
  userAnswer?: EventAnswer | null;
  userNote?: string | null;
  locationName?: string;
  latitude?: number;
  longitude?: number;
  requiredRoles?: string[];
  /** The creator first, then the co-organisers. Missing from older API versions. */
  organisers?: EventResponseUserDto[];
  /** ISO date (UTC) after which nobody can respond; null: no deadline. */
  responseDeadline?: string | null;
  /** The most people that can attend; null: no limit. */
  maxAttendees?: number | null;
  /** The deadline has passed. */
  responsesClosed?: boolean;
  /** As many people accepted as maxAttendees allows; only declining is still possible. */
  isFull?: boolean;
  /** Only in the answer to a create: how many events it made (more than 1 for a repeating event). */
  createdCount?: number | null;
}

/** The signed-in user's personal calendar feed. */
export interface CalendarFeedDto {
  /** Path on the API, starting with /api/. */
  path: string;
}

/** Whether the user organises the event: its creator or a co-organiser. */
export function isEventOrganiser(event: EventDto, userId: string): boolean {
  return event.creatorId === userId || (event.organisers ?? []).some((o) => o.userId === userId);
}

/** The event's organisers, falling back to the creator alone. */
export function eventOrganisers(event: EventDto): EventResponseUserDto[] {
  if (event.organisers?.length) return event.organisers;
  return [
    {
      userId: event.creatorId,
      userName: event.creatorName,
      profilePictureUrl: event.creatorProfilePictureUrl,
    },
  ];
}

export interface EventResponseDto {
  status: EventResponseStatus;
}

export interface PaginationObject<T> {
  items: T[];
  totalCount: number;
}
