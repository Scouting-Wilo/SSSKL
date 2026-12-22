/** GET /api/v1/paymentrequest: the members a payment request can go to. */
export interface PaymentRequestOverview {
  /** False while WhatsApp isn't set up on the server; nothing can be sent then. */
  configured: boolean;
  members: PaymentRequestMember[];
}

export interface PaymentRequestMember {
  userId: string;
  fullName: string;
  saldo: number;
  phoneNumber: string | null;
  lastRequestedOn: string | null;
}

export interface PaymentRequestCreate {
  userIds: string[];
  /** The same amount for everyone; null asks each member what they are short. */
  amount: number | null;
}

export interface PaymentRequestResult {
  sentCount: number;
  failedCount: number;
  results: PaymentRequestResultItem[];
}

export interface PaymentRequestResultItem {
  userId: string;
  fullName: string;
  sent: boolean;
  amount: number;
  error: string | null;
}
