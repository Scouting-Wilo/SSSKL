export enum EventResponseStatus {
  Accepted = 'Accepted',
  Declined = 'Declined'
}

export interface EventResponseUserDto {
  userId: string;
  userName: string;
  profilePictureUrl?: string | null;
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
  userResponse?: EventResponseStatus | null;
  locationName?: string;
  latitude?: number;
  longitude?: number;
  requiredRoles?: string[];
  /** The creator first, then the co-organisers. Missing from older API versions. */
  organisers?: EventResponseUserDto[];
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
