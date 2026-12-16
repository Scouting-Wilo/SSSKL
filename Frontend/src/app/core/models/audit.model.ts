export const AUDIT_CATEGORIES = ['TopUp', 'Order', 'User', 'Product', 'LiveDisplay', 'Setting', 'Role', 'Notification', 'Achievement', 'Maintenance'] as const;
export type AuditCategory = (typeof AUDIT_CATEGORIES)[number];

/** An audit log entry. `before`/`after` are JSON objects as text, with only the changed values on updates. */
export interface AuditEntryDto {
  id: string;
  createdOn: string;
  actorId?: string | null;
  actorName?: string | null;
  action: string;
  category: AuditCategory;
  targetType: string;
  targetId?: string | null;
  targetName?: string | null;
  targetUserId?: string | null;
  targetUserName?: string | null;
  /** The effect on the member's saldo: positive for a top-up or refund. */
  amount?: number | null;
  before?: string | null;
  after?: string | null;
}

export interface PaginatedAuditEntries {
  items: AuditEntryDto[];
  totalCount: number;
}

export interface AuditQuery {
  category?: AuditCategory | null;
  userId?: string | null;
  /** Inclusive, ISO 8601. */
  from?: string | null;
  /** Exclusive, ISO 8601. */
  to?: string | null;
  skip: number;
  take: number;
}
