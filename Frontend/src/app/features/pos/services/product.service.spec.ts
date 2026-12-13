import { vi } from 'vitest';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { ProductCategoryService, ProductService } from './product.service';

describe('ProductService', () => {
  let service: ProductService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        ProductService,
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    service = TestBed.inject(ProductService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  it('should fetch products', () => {
    service.getProducts().subscribe();
    const req = httpMock.expectOne((req) => req.url === '/api/v1/product');
    expect(req.request.method).toBe('GET');
    req.flush([]);
  });

  it('should create product', () => {
    const dto = { name: 'Test', price: 1, stock: 10, enableLeaderboard: true };
    service.createProduct(dto as any).subscribe();
    const req = httpMock.expectOne('/api/v1/product');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(dto);
    req.flush({});
  });

  it('uploads a picture as JSON base64', async () => {
    const file = new File([new Uint8Array([1, 2, 3])], 'cola.png', { type: 'image/png' });
    service.uploadImage('p1', file).subscribe();
    await vi.waitFor(() => httpMock.expectOne('/api/v1/product/p1/image'), { timeout: 1000 }).then(req => {
      expect(req.request.method).toBe('POST');
      expect(req.request.body).toEqual({ fileName: 'cola.png', contentType: 'image/png', base64Content: 'AQID' });
      req.flush({});
    });
  });

  it('manages categories', () => {
    const categories = TestBed.inject(ProductCategoryService);
    categories.reorder(['b', 'a']).subscribe();
    const req = httpMock.expectOne('/api/v1/productcategory/order');
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ ids: ['b', 'a'] });
    req.flush([]);

    categories.delete('a').subscribe();
    expect(httpMock.expectOne('/api/v1/productcategory/a').request.method).toBe('DELETE');

    categories.getAll().subscribe();
    expect(httpMock.expectOne('/api/v1/productcategory').request.method).toBe('GET');
    categories.create('Fris').subscribe();
    const create = httpMock.expectOne(r => r.method === 'POST' && r.url === '/api/v1/productcategory');
    expect(create.request.body).toEqual({ name: 'Fris' });
    categories.rename('a', 'Bier').subscribe();
    const rename = httpMock.expectOne('/api/v1/productcategory/a');
    expect(rename.request.method).toBe('PUT');
    expect(rename.request.body).toEqual({ name: 'Bier' });
  });

  it('deletes a picture', () => {
    service.deleteImage('p1').subscribe();
    expect(httpMock.expectOne('/api/v1/product/p1/image').request.method).toBe('DELETE');
  });

  it('uses defaults for a picture without a name or type', async () => {
    service.uploadImage('p1', new File([new Uint8Array([1])], '')).subscribe();
    await vi.waitFor(() => httpMock.expectOne('/api/v1/product/p1/image'), { timeout: 1000 }).then(req => {
      expect(req.request.body).toEqual(expect.objectContaining({ fileName: 'product-image', contentType: 'application/octet-stream' }));
      req.flush({});
    });
  });
});
