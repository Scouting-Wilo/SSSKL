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
  /** The POS group; null or left out: no category. */
  categoryId?: string | null;
  categoryName?: string | null;
  /** The picture (a square JPEG) under /api/v1/blob/product/image/{id}; null: none. */
  imageUrl?: string | null;
}

/** A group of products on the POS. */
export interface ProductCategoryDto {
  id: string;
  name: string;
  /** The position on the POS, lowest first. */
  sortOrder: number;
}

export interface ProductCreateDto {
  name: string;
  description?: string | null;
  price: number;
  stock: number;
  enableLeaderboard: boolean;
  trackStock: boolean;
  /** Null: no category. */
  categoryId?: string | null;
}

export interface ProductUpdateDto {
  id: string;
  name: string;
  description?: string | null;
  price: number;
  stock: number;
  enableLeaderboard: boolean;
  trackStock: boolean;
  /** Left out: unchanged; the empty GUID (NO_CATEGORY_ID): no category. */
  categoryId?: string;
}

/** Sent as ProductUpdateDto.categoryId to take a product out of its category. */
export const NO_CATEGORY_ID = '00000000-0000-0000-0000-000000000000';

export interface PaginatedProducts {
  items: ProductDto[];
  totalCount: number;
}
