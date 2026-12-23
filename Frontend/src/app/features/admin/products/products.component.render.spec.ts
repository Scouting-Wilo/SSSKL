import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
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
  let messages: { add: ReturnType<typeof vi.fn> };
  const categories = [{ id: 'c1', name: 'Fris', sortOrder: 0 }, { id: 'c2', name: 'Bier', sortOrder: 1 }];

  beforeEach(async () => {
    messages = { add: vi.fn() };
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
        { provide: MessageService, useValue: messages },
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
  async function render() {
    const fixture = TestBed.createComponent(ProductsComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, component: fixture.componentInstance, el: fixture.nativeElement as HTMLElement };
  }

  it('shows product pictures and counts products per category', async () => {
    productService['getProducts'].mockReturnValue(of({
      items: [{ ...row, categoryId: 'c1', imageUrl: '/api/v1/blob/product/image/x' }, { ...low, categoryId: 'c1' }, untracked], totalCount: 3,
    }));
    const { component, el } = await render();

    expect(el.querySelector('tbody img')).not.toBeNull();
    expect(component.productCountByCategory().get('c1')).toBe(2);
  });

  it('says when there are no products or categories', async () => {
    productService['getProducts'].mockReturnValue(of({ items: [], totalCount: 0 }));
    categoryService['getAll'].mockReturnValue(of([]));
    const { el } = await render();
    const t = TestBed.inject(LanguageService).t();

    expect(el.textContent).toContain(t.no_products);
    expect(el.textContent).toContain(t.no_categories);
  });

  it('reports failed loads', async () => {
    productService['getProducts'].mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500 })));
    categoryService['getAll'].mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500 })));
    const { component } = await render();

    expect(component.loading()).toBe(false);
    expect(messages.add).toHaveBeenCalledTimes(2);
  });

  it('renames a category in the dialog and in the product list', async () => {
    productService['getProducts'].mockReturnValue(of({ items: [{ ...row, categoryId: 'c1', categoryName: 'Fris' }, low], totalCount: 2 }));
    categoryService['rename'].mockImplementation((id: string, name: string) => of({ id, name, sortOrder: 0 }));
    const { fixture, component } = await render();

    component.openRenameCategory(categories[0]);
    fixture.detectChanges();
    expect(component.renameCategoryName.value).toBe('Fris');
    expect(document.body.textContent).toContain(TestBed.inject(LanguageService).t().rename_category_title);

    component.renameCategoryName.setValue(' Frisdrank ');
    component.saveRenameCategory();
    fixture.detectChanges();

    expect(categoryService['rename']).toHaveBeenCalledWith('c1', 'Frisdrank');
    expect(component.categories()[0].name).toBe('Frisdrank');
    expect(component.products()[0].categoryName).toBe('Frisdrank');
    expect(component.renamingCategory()).toBeNull();

    component.saveRenameCategory();
    expect(categoryService['rename']).toHaveBeenCalledTimes(1);
  });

  it('shows the API\'s message when a category name is taken', async () => {
    const conflict = () => throwError(() => new HttpErrorResponse({ status: 409, error: { detail: 'Bestaat al' } }));
    categoryService['create'].mockReturnValue(conflict());
    categoryService['rename'].mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500 })));
    const { component } = await render();

    component.newCategoryName.setValue('Fris');
    component.addCategory();
    expect(messages.add).toHaveBeenLastCalledWith(expect.objectContaining({ detail: 'Bestaat al' }));
    expect(component.savingCategory()).toBe(false);

    component.openRenameCategory(categories[1]);
    component.saveRenameCategory();
    expect(messages.add).toHaveBeenLastCalledWith(expect.objectContaining({ detail: TestBed.inject(LanguageService).t().update_failed }));
  });

  it('puts the order back when reordering fails and ignores moves past the ends', async () => {
    categoryService['reorder'].mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500 })));
    const { component } = await render();

    component.moveCategory(categories[0], -1);
    expect(categoryService['reorder']).not.toHaveBeenCalled();

    component.moveCategory(categories[0], 1);
    expect(component.categories().map(c => c.id)).toEqual(['c1', 'c2']);
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error' }));
  });

  it('deletes a category after confirming and clears it from its products', async () => {
    productService['getProducts'].mockReturnValue(of({ items: [{ ...row, categoryId: 'c1', categoryName: 'Fris' }, low], totalCount: 2 }));
    const { fixture, component } = await render();
    const confirm = vi.spyOn(fixture.debugElement.injector.get(ConfirmationService), 'confirm');

    component.confirmDeleteCategory(categories[0]);
    confirm.mock.calls[0][0].accept!();

    expect(categoryService['delete']).toHaveBeenCalledWith('c1');
    expect(component.categories().map(c => c.id)).toEqual(['c2']);
    expect(component.products()[0].categoryId).toBeNull();

    categoryService['delete'].mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500 })));
    component.deleteCategory(categories[1]);
    expect(messages.add).toHaveBeenLastCalledWith(expect.objectContaining({ detail: TestBed.inject(LanguageService).t().delete_failed }));
  });

  it('shows the chosen picture with a remove button and refuses too large files', async () => {
    URL.createObjectURL = vi.fn(() => 'blob:preview');
    URL.revokeObjectURL = vi.fn();
    const { fixture, component } = await render();

    component.openCreateDialog();
    component.onPictureSelected({ target: { files: [new File(['x'], 'a.png', { type: 'image/png' })] } } as unknown as Event);
    fixture.detectChanges();
    expect(document.body.querySelector('img[src="blob:preview"]')).not.toBeNull();

    const big = new File(['x'], 'big.png', { type: 'image/png' });
    Object.defineProperty(big, 'size', { value: 50 * 1024 * 1024 });
    component.onPictureSelected({ target: { files: [big] } } as unknown as Event);
    expect(messages.add).toHaveBeenLastCalledWith(expect.objectContaining({ detail: TestBed.inject(LanguageService).t().product_picture_too_large }));

    component.onPictureSelected({ target: { files: [] } } as unknown as Event);
    component.removePicture();
    fixture.detectChanges();
    expect(component.imagePreview()).toBeNull();
    fixture.destroy();
  });

  it('keeps the saved product when only the picture fails, and shows save errors', async () => {
    URL.createObjectURL = vi.fn(() => 'blob:preview');
    URL.revokeObjectURL = vi.fn();
    productService['uploadImage'].mockReturnValue(throwError(() => new HttpErrorResponse({ status: 400, error: 'Onleesbare afbeelding' })));
    const { component } = await render();

    component.openCreateDialog();
    component.productForm.patchValue({ name: 'Ranja', price: 1 });
    component.onPictureSelected({ target: { files: [new File(['x'], 'r.png', { type: 'image/png' })] } } as unknown as Event);
    component.saveProduct();
    expect(messages.add).toHaveBeenLastCalledWith(expect.objectContaining({ severity: 'warn', detail: 'Onleesbare afbeelding' }));
    expect(component.dialogVisible()).toBe(false);

    productService['updateProduct'].mockReturnValue(throwError(() => new HttpErrorResponse({ status: 409, error: { detail: 'Naam bestaat al' } })));
    component.openEditDialog(row);
    component.saveProduct();
    expect(messages.add).toHaveBeenLastCalledWith(expect.objectContaining({ severity: 'error', detail: 'Naam bestaat al' }));

    productService['createProduct'].mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500 })));
    component.openCreateDialog();
    component.productForm.patchValue({ name: 'Ranja', price: 1 });
    component.saveProduct();
    expect(messages.add).toHaveBeenLastCalledWith(expect.objectContaining({ severity: 'error' }));
    expect(component.dialogVisible()).toBe(true);
  });

  it('asks before closing the product dialog with unsaved changes, and closes at once without', async () => {
    const fixture = TestBed.createComponent(ProductsComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    const component = fixture.componentInstance;
    const confirmation = fixture.debugElement.injector.get(ConfirmationService);
    const confirm = vi.spyOn(confirmation, 'confirm');

    component.openEditDialog(row);
    expect(component.hasUnsavedChanges()).toBe(false);
    component.requestCloseDialog();
    expect(confirm).not.toHaveBeenCalled();
    expect(component.dialogVisible()).toBe(false);

    component.openEditDialog(row);
    component.productForm.controls.name.setValue('Cola Zero');
    component.productForm.controls.name.markAsDirty();
    confirm.mockImplementationOnce((options: any) => { options.reject(); return confirmation; });
    component.requestCloseDialog();
    expect(confirm).toHaveBeenCalledTimes(1);
    expect(component.dialogVisible()).toBe(true);

    confirm.mockImplementationOnce((options: any) => { options.accept(); return confirmation; });
    component.onEscape();
    expect(component.dialogVisible()).toBe(false);

    // Opening another product starts clean again.
    component.openEditDialog(low);
    expect(component.hasUnsavedChanges()).toBe(false);
  });
});
