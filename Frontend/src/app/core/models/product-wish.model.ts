export type ProductWishStatus = 'open' | 'added' | 'declined';

/** A product a member would like the bar to sell, with its votes (GET /api/v1/productwish). */
export interface ProductWishDto {
  id: string;
  name: string;
  note?: string | null;
  createdOn: string;
  createdById: string;
  createdByName?: string | null;
  status: ProductWishStatus;
  statusChangedOn?: string | null;
  voteCount: number;
  hasVoted: boolean;
  canDelete: boolean;
}

export interface ProductWishListDto {
  /** Most votes first. */
  items: ProductWishDto[];
  /** Admins: may mark wishes as added or declined. */
  canManage: boolean;
}

export interface ProductWishCreateDto {
  name: string;
  note?: string | null;
}
