import { ApplicationUserDto } from './application-user.model';
import { ProductCategoryDto, ProductDto } from './product.model';

export interface OrderSubmitDto {
  products: string[];
  users: string[];
  amount: number;
  split: boolean;
  /** Optional: a different amount per product (product id → amount); the others use amount. */
  productAmounts?: Record<string, number>;
}

export interface OrderInitializeDto {
  users?: ApplicationUserDto[];
  products?: ProductDto[];
  /** The signed-in user's most ordered products, most ordered first; shown first at the POS. */
  frequentProductIds?: string[];
  /** The product categories in POS order; older APIs leave it out (no grouping). */
  categories?: ProductCategoryDto[];
}

/** The response to placing an order. */
export interface OrderPlacedDto {
  orderIds: string[];
  /** ISO date (UTC) until which the orders can be undone. */
  undoUntil: string;
}

/** What the signed-in user spent in one calendar month. */
export interface MonthlySpendingDto {
  year: number;
  /** 1 to 12. */
  month: number;
  total: number;
  amount: number;
  products: { productName: string; amount: number; total: number }[];
}

export interface OrderDto {
  id: string;
  createdOn: string;
  productId?: string;
  productName: string;
  userId?: string;
  userFullName: string;
  amount: number;
  paid: number;
  profilePictureUrl?: string;
  /** Personal orders only: whether you can still delete it yourself; otherwise ask for a correction. Older APIs leave it out. */
  canDelete?: boolean | null;
  /** Personal orders only: the latest correction request for this order. */
  correctionStatus?: OrderCorrectionStatus | null;
}

export type OrderCorrectionStatus = 'Pending' | 'Approved' | 'Rejected';

/** A member's request to take back an order, as admins see it. */
export interface OrderCorrectionDto {
  id: string;
  createdOn: string;
  /** Null once the order is deleted. */
  orderId?: string | null;
  orderCreatedOn: string;
  productName: string;
  amount: number;
  paid: number;
  userId: string;
  userFullName: string;
  reason: string;
  status: OrderCorrectionStatus;
  handledOn?: string | null;
  handledByFullName?: string | null;
  adminNote?: string | null;
}

export interface PaginatedOrderCorrections {
  items: OrderCorrectionDto[];
  totalCount: number;
}

export interface PaginatedOrders {
  items: OrderDto[];
  totalCount: number;
}
