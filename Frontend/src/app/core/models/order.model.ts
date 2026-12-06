import { ApplicationUserDto } from './application-user.model';
import { ProductDto } from './product.model';

export interface OrderSubmitDto {
  products: string[];
  users: string[];
  amount: number;
  split: boolean;
}

export interface OrderInitializeDto {
  users?: ApplicationUserDto[];
  products?: ProductDto[];
  /** The signed-in user's most ordered products, most ordered first; shown first at the POS. */
  frequentProductIds?: string[];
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
}

export interface PaginatedOrders {
  items: OrderDto[];
  totalCount: number;
}
