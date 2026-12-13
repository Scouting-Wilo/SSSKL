import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { MessageService } from 'primeng/api';
import { vi } from 'vitest';
import ProductsComponent from './products.component';
import { ProductCategoryService, ProductService } from '../../pos/services/product.service';
import { NO_CATEGORY_ID } from '../../../core/models/product.model';
import { LanguageService } from '../../../core/services/language.service';

describe('ProductsComponent (rendered, mobile layout)', () => {
  const row: any = { id: 'p1', name: 'Cola', description: 'Koud', price: 1.5, stock: 10, enableLeaderboard: true };
  const low: any = { id: 'p2', name: 'Bier', price: 1, stock: 2, enableLeaderboard: true, trackStock: true, isLowStock: true };
  const empty: any = { id: 'p3', name: 'Chips', price: 1, stock: 0, enableLeaderboard: true, trackStock: true, isLowStock: true };
  const untracked: any = { id: 'p4', name: 'Water', price: 0, stock: 0, enableLeaderboard: false, trackStock: false };

  let productService: Record<string, ReturnType<typeof vi.fn>>;
  let categoryService: Record<string, ReturnType<typeof vi.fn>>;
  const categories = [{ id: 'c1', name: 'Fris', sortOrder: 0 }, { id: 'c2', name: 'Bier', sortOrder: 1 }];

  beforeEach(async () => {
    productService = {
      getProducts: vi.fn(() => of({ items: [row, low, empty, untracked], totalCount: 4 })),
      createProduct: vi.fn(() => of({ ...row, id: 'new' })),
      updateProduct: vi.fn(() => of(void 0)),
      uploadImage: vi.fn(() => of(row)),
      deleteImage: vi.fn(() => of(void 0)),
    };
    categoryService = {
      getAll: vi.fn(() => of(categories)),
      create: vi.fn((name: string) => of({ id: 'c3', name, sortOrder: 2 })),
      rename: vi.fn(),
      reorder: vi.fn((ids: string[]) => of(ids.map((id, i) => ({ ...categories.find(c => c.id === id)!, sortOrder: i })))),
      delete: vi.fn(() => of(void 0)),
    };
    await TestBed.configureTestingModule({
      imports: [ProductsComponent, NoopAnimationsModule],
      providers: [
        provideRouter([]),
        { provide: MessageService, useValue: { add: vi.fn() } },
        { provide: ProductService, useValue: productService },
        { provide: ProductCategoryService, useValue: categoryService },
      ],
    }).compileComponents();
  });

  it('marks the table as stackable and labels every body cell with its column header', async () => {
    const fixture = TestBed.createComponent(ProductsComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const el: HTMLElement = fixture.nativeElement;
    const ls = TestBed.inject(LanguageService);
    const t = ls.t() as Record<string, string>;

    expect(el.querySelector('p-table.responsive-stack-table')).not.toBeNull();
    expect(el.textContent).toContain('Cola');
    const labels = Array.from(el.querySelectorAll('tbody tr:first-child td')).map((td) => td.getAttribute('data-label'));
    expect(labels).toEqual(['product_name', 'product_category', 'product_description', 'price', 'stock', 'leaderboard', 'actions'].map((k) => t[k]));
  });

  it('flags low stock and shows untracked stock', async () => {
    const fixture = TestBed.createComponent(ProductsComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const rows = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('tbody tr'));
    const stockCell = (i: number) => rows[i].querySelectorAll('td')[4].textContent ?? '';
    expect(stockCell(0)).not.toContain('Bijna op');
    expect(stockCell(1)).toContain('Bijna op');
    expect(stockCell(2)).toContain('Op');
    expect(stockCell(3)).toContain('Niet bijgehouden');
  });

  it('hides the stock field when stock is not tracked and sends the toggle', async () => {
    const fixture = TestBed.createComponent(ProductsComponent);
    const component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();

    component.openEditDialog(untracked);
    fixture.detectChanges();
    expect(component.trackStock()).toBe(false);
    expect(document.querySelector('#stock')).toBeNull();

    component.productForm.controls.trackStock.setValue(true);
    fixture.detectChanges();
    expect(document.querySelector('#stock')).not.toBeNull();
  });

  it('sends the category, "no category" as the empty id, and uploads a chosen picture after saving', async () => {
    const fixture = TestBed.createComponent(ProductsComponent);
    const component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();

    component.openEditDialog({ ...row, categoryId: 'c1', imageUrl: '/api/v1/blob/product/image/x' });
    expect(component.productForm.controls.categoryId.value).toBe('c1');
    expect(component.imagePreview()).toBe('/api/v1/blob/product/image/x');
    component.productForm.controls.categoryId.setValue('');
    component.saveProduct();
    expect(productService['updateProduct']).toHaveBeenCalledWith('p1', expect.objectContaining({ categoryId: NO_CATEGORY_ID }));
    expect(productService['uploadImage']).not.toHaveBeenCalled();
    expect(productService['deleteImage']).not.toHaveBeenCalled();

    URL.createObjectURL = vi.fn(() => 'blob:preview');
    URL.revokeObjectURL = vi.fn();
    component.openCreateDialog();
    component.productForm.patchValue({ name: 'Ranja', price: 1, categoryId: 'c2' });
    const file = new File(['x'], 'ranja.png', { type: 'image/png' });
    component.onPictureSelected({ target: { files: [file] } } as unknown as Event);
    expect(component.imagePreview()).toBe('blob:preview');
    component.saveProduct();
    expect(productService['createProduct']).toHaveBeenCalledWith(expect.objectContaining({ name: 'Ranja', categoryId: 'c2' }));
    expect(productService['uploadImage']).toHaveBeenCalledWith('new', file);
  });

  it('deletes the picture when it was removed', async () => {
    const fixture = TestBed.createComponent(ProductsComponent);
    const component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();

    component.openEditDialog({ ...row, imageUrl: '/api/v1/blob/product/image/x' });
    component.removePicture();
    component.saveProduct();

    expect(productService['deleteImage']).toHaveBeenCalledWith('p1');
  });

  it('refuses HEIC pictures before uploading', async () => {
    const fixture = TestBed.createComponent(ProductsComponent);
    const component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();

    component.openCreateDialog();
    component.onPictureSelected({ target: { files: [new File(['x'], 'a.heic', { type: 'image/heic' })] } } as unknown as Event);

    expect(component.imagePreview()).toBeNull();
  });

  it('lists, adds and reorders categories', async () => {
    const fixture = TestBed.createComponent(ProductsComponent);
    const component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const names = () => Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('li .truncate')).map(e => e.textContent?.trim());
    expect(names()).toEqual(['Fris', 'Bier']);

    component.moveCategory(categories[1], -1);
    expect(categoryService['reorder']).toHaveBeenCalledWith(['c2', 'c1']);
    fixture.detectChanges();
    expect(names()).toEqual(['Bier', 'Fris']);

    component.newCategoryName.setValue('  Snacks ');
    component.addCategory();
    expect(categoryService['create']).toHaveBeenCalledWith('Snacks');
    expect(component.categories().map(c => c.name)).toEqual(['Bier', 'Fris', 'Snacks']);
    expect(component.categoryOptions()[0].value).toBe('');
  });
});
