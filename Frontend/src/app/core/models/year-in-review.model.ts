/** GET /api/v1/yearinreview: whether the Jaaroverzicht can be opened, and for which year. */
export interface YearInReviewStatusDto {
  /** Members: while it's live; admins: always (as a preview). */
  available: boolean;
  year?: number | null;
  /** The go-live day admins set (yyyy-MM-dd); null when not scheduled. */
  liveOn?: string | null;
  /** The last day it can be opened (yyyy-MM-dd). */
  availableUntil?: string | null;
  /** Only an admin's preview: members can't open it (yet, or any more). */
  isPreview: boolean;
}

export interface YearInReviewProductDto {
  name: string;
  items: number;
  spent: number;
  imageUrl?: string | null;
}

export interface YearInReviewEveningDto {
  /** yyyy-MM-dd; orders after midnight count for the evening before. */
  date: string;
  items: number;
  spent: number;
}

export interface YearInReviewQuoteDto {
  id: string;
  text: string;
  votes: number;
}

/** GET /api/v1/yearinreview/me?year=: a member's year in numbers. */
export interface YearInReviewDto {
  year: number;
  displayName: string;
  totalOrders: number;
  totalItems: number;
  totalSpent: number;
  totalTopUp: number;
  activeDays: number;
  topProducts: YearInReviewProductDto[];
  longestStreak: number;
  longestStreakFrom?: string | null;
  longestStreakTo?: string | null;
  busiestEvening?: YearInReviewEveningDto | null;
  eventsAttended: number;
  bestQuote?: YearInReviewQuoteDto | null;
  rank?: number | null;
  rankOf: number;
}
