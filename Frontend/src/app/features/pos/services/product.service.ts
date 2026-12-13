import { inject, Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { from, Observable, switchMap } from 'rxjs';
import { ProductDto, ProductCreateDto, ProductUpdateDto, PaginatedProducts, ProductCategoryDto } from '../../../core/models/product.model';
import { fileToBase64 } from '../../../shared/utils/file-to-base64';

@Injectable({
  providedIn: 'root'
})
export class ProductService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/v1/product';

  getProducts(skip: number = 0, take: number = 1000, all: boolean = false): Observable<PaginatedProducts | ProductDto[]> {
    return this.http.get<PaginatedProducts | ProductDto[]>(this.baseUrl, {
      params: { skip, take, all: all.toString() }
    });
  }

  getProduct(id: string): Observable<ProductDto> {
    return this.http.get<ProductDto>(`${this.baseUrl}/${id}`);
  }

  createProduct(dto: ProductCreateDto): Observable<ProductDto> {
    return this.http.post<ProductDto>(this.baseUrl, dto);
  }

  updateProduct(id: string, dto: ProductUpdateDto): Observable<void> {
    return this.http.put<void>(`${this.baseUrl}/${id}`, dto);
  }

  deleteProduct(id: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${id}`);
  }

  /** Sets the POS picture (the API crops it square); JSON base64, see fileToBase64. */
  uploadImage(id: string, file: File): Observable<ProductDto> {
    return from(fileToBase64(file)).pipe(
      switchMap(base64Content => this.http.post<ProductDto>(`${this.baseUrl}/${id}/image`, {
        fileName: file.name || 'product-image',
        contentType: file.type || 'application/octet-stream',
        base64Content
      }))
    );
  }

  deleteImage(id: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${id}/image`);
  }
}

/** The POS product categories: everyone signed in reads them, admins manage them. */
@Injectable({
  providedIn: 'root'
})
export class ProductCategoryService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/v1/productcategory';

  getAll(): Observable<ProductCategoryDto[]> {
    return this.http.get<ProductCategoryDto[]>(this.baseUrl);
  }

  create(name: string): Observable<ProductCategoryDto> {
    return this.http.post<ProductCategoryDto>(this.baseUrl, { name });
  }

  rename(id: string, name: string): Observable<ProductCategoryDto> {
    return this.http.put<ProductCategoryDto>(`${this.baseUrl}/${id}`, { name });
  }

  /** Every category id, first one first; returns the categories in their new order. */
  reorder(ids: string[]): Observable<ProductCategoryDto[]> {
    return this.http.put<ProductCategoryDto[]>(`${this.baseUrl}/order`, { ids });
  }

  /** Its products move to "no category". */
  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${id}`);
  }
}
