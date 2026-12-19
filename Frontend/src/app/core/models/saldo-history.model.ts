export type SaldoHistoryKind = 'order' | 'topUp' | 'charge' | 'transferIn' | 'transferOut';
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
}

export interface SaldoHistoryDto {
  items: SaldoHistoryEntryDto[];
  totalCount: number;
  currentSaldo: number;
}
