export type SaldoHistoryKind = 'order' | 'topUp' | 'charge' | 'transferIn' | 'transferOut' | 'refund';
export type SaldoHistoryFilter = 'all' | 'orders' | 'topups' | 'transfers';

/** One change of the saldo (GET /api/v1/saldohistory). */
export interface SaldoHistoryEntryDto {
  id: string;
  /** Unknown kinds (from a newer API) show as a plain line. */
  kind: SaldoHistoryKind | string;
  createdOn: string;
  /** Signed: negative took money off the saldo. */
  amount: number;
  productName?: string | null;
  quantity?: number | null;
  description?: string | null;
  otherUserId?: string | null;
  otherUserName?: string | null;
  /** The saldo right after this change; null on a filtered list. */
  balanceAfter?: number | null;
  /** Orders: an approved correction took it back (a refund line follows); the id is then the correction's. */
  refunded?: boolean | null;
  /** Orders: you can still delete it yourself. */
  canDelete?: boolean | null;
  /** Orders: the latest correction request's status. */
  correctionStatus?: 'Pending' | 'Approved' | 'Rejected' | null;
}

/** "Zo waardeer je op" (GET /api/v1/TopUp/instructions). */
export interface TopUpInstructionsDto {
  configured: boolean;
  text?: string | null;
  iban?: string | null;
  accountName?: string | null;
  paymentLink?: string | null;
  showQr: boolean;
}

export interface SaldoHistoryDto {
  items: SaldoHistoryEntryDto[];
  totalCount: number;
  currentSaldo: number;
}
