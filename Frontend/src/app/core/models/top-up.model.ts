export interface TopUpDto {
  id: string;
  userName?: string;
  saldo: number;
  createdOn: string;
  /** Why the saldo changed, e.g. "Contributie 2027" for a charge (negative saldo); null for plain top-ups. */
  description?: string | null;
}

/** Charges an amount to many members at once (POST /api/v1/topup/charge and its preview). */
export interface MemberChargeDto {
  userIds: string[];
  /** Positive: what is taken off each saldo. */
  amount: number;
  description: string;
  /** Book it even for members who go below the MinimumSaldo setting; without it the API answers 409. */
  allowBelowMinimum?: boolean;
}

export interface MemberChargePreviewItemDto {
  userId: string;
  fullName: string;
  saldo: number;
  newSaldo: number;
  belowMinimum: boolean;
}

export interface MemberChargePreviewDto {
  /** Null: no limit. */
  minimumSaldo: number | null;
  members: MemberChargePreviewItemDto[];
  belowMinimumCount: number;
  total: number;
}

export interface MemberChargeResultDto {
  count: number;
  total: number;
  belowMinimumCount: number;
}

export interface PaginatedTopUps {
  items: TopUpDto[];
  totalCount: number;
}

export interface TopUpCreateDto {
  userName: string;
  saldo: number;
}
