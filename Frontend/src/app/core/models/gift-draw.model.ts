/** A member in a gift draw (lootjes trekken). `wishlist` is only filled in for the member you drew. */
export interface GiftDrawMemberDto {
  id: string;
  fullName: string;
  profilePictureUrl?: string | null;
  hasWishlist?: boolean;
  wishlist?: string | null;
}

/** A gift draw as the signed-in member sees it (GET /api/v1/giftdraw): only their own lot. */
export interface GiftDrawDto {
  id: string;
  name: string;
  description?: string | null;
  budget?: number | null;
  /** yyyy-MM-dd */
  exchangeOn?: string | null;
  createdOn: string;
  createdById: string;
  createdByName?: string | null;
  drawnOn?: string | null;
  isDrawn: boolean;
  participantCount: number;
  isParticipant: boolean;
  /** The organiser or an admin. */
  canManage: boolean;
  myWishlist?: string | null;
  /** Whom you drew, with their wish list. */
  recipient?: GiftDrawMemberDto | null;
  participants: GiftDrawMemberDto[];
}

export interface GiftDrawSaveDto {
  name: string;
  description?: string | null;
  budget?: number | null;
  exchangeOn?: string | null;
  /** Only on create: the organiser takes part too. */
  join?: boolean;
}
