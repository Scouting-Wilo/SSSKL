/** Sends part of your saldo to another member (POST /api/v1/saldotransfer). */
export interface SaldoTransferCreateDto {
  recipientId: string;
  /** Positive, at most 2 decimals and at most your saldo: a transfer never takes you below € 0. */
  amount: number;
  message?: string | null;
}

/** A transfer you sent or received. */
export interface SaldoTransferDto {
  id: string;
  createdOn: string;
  amount: number;
  message?: string | null;
  senderId: string;
  senderName: string;
  recipientId: string;
  recipientName: string;
  /** True when you received it. */
  incoming: boolean;
}

export interface SaldoTransferRecipientDto {
  id: string;
  fullName: string;
  profileImageId?: string | null;
}

export interface PaginatedSaldoTransfers {
  items: SaldoTransferDto[];
  totalCount: number;
}
