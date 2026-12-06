export interface ProductDto {
  id: string;
  name: string;
  description?: string | null;
  price: number;
  stock: number;
  enableLeaderboard: boolean;
  /** False: orders don't count down the stock and the product is always available. Older APIs leave it out (tracked). */
  trackStock?: boolean;
  /** The stock is tracked and at or below the low-stock threshold. */
  isLowStock?: boolean;
}

export interface ProductCreateDto {
  name: string;
  description?: string | null;
  price: number;
  stock: number;
  enableLeaderboard: boolean;
  trackStock: boolean;
}

export interface ProductUpdateDto {
  id: string;
  name: string;
  description?: string | null;
  price: number;
  stock: number;
  enableLeaderboard: boolean;
  trackStock: boolean;
}

export interface PaginatedProducts {
  items: ProductDto[];
  totalCount: number;
}
