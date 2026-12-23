import { Component, ChangeDetectionStrategy, inject, signal, computed, OnInit, OnDestroy } from '@angular/core';
import { HasUnsavedChanges, warnBeforeUnload } from '../../../core/guards/unsaved-changes.guard';
import { finalize, map, Observable, of, switchMap } from 'rxjs';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { CurrencyPipe } from '@angular/common';
import { TableModule } from '@openng/optimus-ui/table';
import { ButtonModule } from '@openng/optimus-ui/button';
import { DialogModule } from '@openng/optimus-ui/dialog';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { InputNumberModule } from '@openng/optimus-ui/inputnumber';
import { MessageService, ConfirmationService } from '@openng/optimus-ui/api';
import { ConfirmDialogModule } from '@openng/optimus-ui/confirmdialog';
import { CardModule } from '@openng/optimus-ui/card';
import { ToggleSwitchModule } from '@openng/optimus-ui/toggleswitch';
import { TagModule } from '@openng/optimus-ui/tag';
import { SelectModule } from '@openng/optimus-ui/select';
import { HttpErrorResponse } from '@angular/common/http';
import { ProductCategoryService, ProductService } from '../../pos/services/product.service';
import { ProductDto, ProductCreateDto, ProductUpdateDto, PaginatedProducts, ProductCategoryDto, NO_CATEGORY_ID } from '../../../core/models/product.model';
import { LanguageService } from '../../../core/services/language.service';
import { ResolveApiUrlPipe } from '../../../shared/pipes/resolve-api-url.pipe';

/** The longest category name the API accepts. */
const MAX_CATEGORY_NAME = 50;
/** Larger photos are refused before uploading; the API re-encodes to a 512 px square anyway. */
const MAX_IMAGE_BYTES = 10 * 1024 * 1024;

@Component({
  selector: 'app-products',
  imports: [
    ReactiveFormsModule,
    CurrencyPipe,
    TableModule,
    ButtonModule,
    DialogModule,
    InputTextModule,
    InputNumberModule,
    ConfirmDialogModule,
    CardModule,
    ToggleSwitchModule,
    TagModule,
    SelectModule,
    ResolveApiUrlPipe
  ],
  template: `
    <div class="flex flex-wrap justify-between items-center gap-2 mb-4">
      <h1 class="text-2xl font-bold m-0 text-surface-900 dark:text-surface-0">{{ ls.t().products }}</h1>
      <div class="flex gap-2">
        <p-button icon="pi pi-plus" severity="info" [rounded]="true" (onClick)="openCreateDialog()" [ariaLabel]="ls.t().add_product"></p-button>
        <p-button icon="pi pi-refresh" [rounded]="true" (onClick)="loadProducts()" [ariaLabel]="ls.t().refresh"></p-button>
      </div>
    </div>
    <p-confirm-dialog></p-confirm-dialog>
    <p-card>
      <p-table class="responsive-stack-table" stripedRows [value]="products()" [loading]="loading()" [paginator]="true" [rows]="10" [totalRecords]="totalRecords()">
        <ng-template #header>
          <tr>
            <th>{{ ls.t().product_name }}</th>
            <th>{{ ls.t().product_category }}</th>
            <th>{{ ls.t().product_description }}</th>
            <th>{{ ls.t().price }}</th>
            <th>{{ ls.t().stock }}</th>
            <th class="text-center">{{ ls.t().leaderboard }}</th>
            <th class="w-32">{{ ls.t().actions }}</th>
          </tr>
        </ng-template>
        <ng-template #body let-product>
          <tr>
            <td [attr.data-label]="ls.t().product_name">
              <span class="inline-flex items-center gap-3">
                @if (product.imageUrl) {
                  <img [src]="product.imageUrl | resolveApiUrl" alt="" width="40" height="40" loading="lazy" class="w-10 h-10 rounded-lg object-cover" />
                }
                {{ product.name }}
              </span>
            </td>
            <td [attr.data-label]="ls.t().product_category">
              {{ product.categoryName ?? ls.t().no_category }}
            </td>
            <td class="stack-cell-block" [attr.data-label]="ls.t().product_description">{{ product.description }}</td>
            <td [attr.data-label]="ls.t().price">{{ product.price | currency:'EUR' }}</td>
            <td [attr.data-label]="ls.t().stock">
              @if (product.trackStock === false) {
                <span class="text-surface-500 dark:text-surface-400">{{ ls.t().stock_not_tracked }}</span>
              } @else {
                <span class="inline-flex items-center gap-2">
                  {{ product.stock }}
                  @if (product.isLowStock) {
                    <p-tag severity="warn" icon="pi pi-exclamation-triangle" [value]="product.stock <= 0 ? ls.t().out_of_stock : ls.t().low_stock"></p-tag>
                  }
                </span>
              }
            </td>
            <td class="text-center" [attr.data-label]="ls.t().leaderboard">
              <i class="pi" [class.pi-check-circle]="product.enableLeaderboard" [class.text-primary-500]="product.enableLeaderboard" [class.pi-times-circle]="!product.enableLeaderboard" [class.text-red-500]="!product.enableLeaderboard"></i>
            </td>
            <td [attr.data-label]="ls.t().actions">
              <div class="flex gap-2">
                <p-button icon="pi pi-pencil" [rounded]="true" [text]="true" severity="info" (onClick)="openEditDialog(product)" [ariaLabel]="ls.t().edit"></p-button>
                <p-button icon="pi pi-trash" [rounded]="true" [text]="true" severity="danger" (onClick)="confirmDelete(product)" [loading]="deletingProductId() === product.id" [ariaLabel]="ls.t().delete"></p-button>
              </div>
            </td>
          </tr>
        </ng-template>
        <ng-template #emptymessage>
          <tr>
            <td colspan="7" class="text-center p-4 text-surface-500">{{ ls.t().no_products }}</td>
          </tr>
        </ng-template>
      </p-table>
    </p-card>

    <p-card class="block mt-4">
      <h2 class="text-xl font-bold m-0 mb-1 text-surface-900 dark:text-surface-0">{{ ls.t().product_categories }}</h2>
      <p class="mt-0 mb-4 text-surface-600 dark:text-surface-300">{{ ls.t().product_categories_hint }}</p>
      <form class="flex gap-2 mb-4" (ngSubmit)="addCategory()">
        <label for="new-category" class="sr-only">{{ ls.t().new_category }}</label>
        <input pInputText id="new-category" [formControl]="newCategoryName" [placeholder]="ls.t().new_category"
          [maxlength]="maxCategoryName" class="flex-1 min-w-0" />
        <p-button type="submit" icon="pi pi-plus" [label]="ls.t().add" [loading]="savingCategory()"
          [disabled]="newCategoryName.invalid || !newCategoryName.value.trim()"></p-button>
      </form>
      @if (categories().length === 0) {
        <p class="m-0 text-surface-500 dark:text-surface-400">{{ ls.t().no_categories }}</p>
      } @else {
        <ul class="list-none m-0 p-0 flex flex-col gap-2" [attr.aria-label]="ls.t().product_categories">
          @for (category of categories(); track category.id; let first = $first; let last = $last) {
            <li class="flex items-center gap-2 rounded-xl px-3 py-2 bg-surface-50 dark:bg-surface-800">
              <span class="flex-1 min-w-0 truncate font-medium">{{ category.name }}</span>
              <span class="text-sm text-surface-500 dark:text-surface-400 tabular-nums">{{ ls.translate('category_product_count', { count: productCountByCategory().get(category.id) ?? 0 }) }}</span>
              <p-button icon="pi pi-arrow-up" [rounded]="true" [text]="true" [disabled]="first || savingCategory()"
                (onClick)="moveCategory(category, -1)" [ariaLabel]="ls.translate('move_category_up', { name: category.name })"></p-button>
              <p-button icon="pi pi-arrow-down" [rounded]="true" [text]="true" [disabled]="last || savingCategory()"
                (onClick)="moveCategory(category, 1)" [ariaLabel]="ls.translate('move_category_down', { name: category.name })"></p-button>
              <p-button icon="pi pi-pencil" [rounded]="true" [text]="true" severity="info"
                (onClick)="openRenameCategory(category)" [ariaLabel]="ls.translate('rename_category', { name: category.name })"></p-button>
              <p-button icon="pi pi-trash" [rounded]="true" [text]="true" severity="danger"
                (onClick)="confirmDeleteCategory(category)" [ariaLabel]="ls.translate('delete_category', { name: category.name })"></p-button>
            </li>
          }
        </ul>
      }
    </p-card>

    <p-dialog [header]="ls.t().rename_category_title" [visible]="renamingCategory() !== null" (visibleChange)="$event || renamingCategory.set(null)"
      [modal]="true" [style]="{width: '400px'}" [breakpoints]="{'768px': '90vw'}">
      <form (ngSubmit)="saveRenameCategory()" class="flex flex-col gap-2 mt-2">
        <label for="rename-category">{{ ls.t().product_name }}</label>
        <input pInputText id="rename-category" [formControl]="renameCategoryName" [maxlength]="maxCategoryName" class="w-full" />
      </form>
      <ng-template #footer>
        <p-button [label]="ls.t().cancel" icon="pi pi-times" [text]="true" severity="secondary" (onClick)="renamingCategory.set(null)"></p-button>
        <p-button [label]="ls.t().save" icon="pi pi-check" (onClick)="saveRenameCategory()" [loading]="savingCategory()"
          [disabled]="renameCategoryName.invalid || !renameCategoryName.value.trim()"></p-button>
      </ng-template>
    </p-dialog>

    <!-- Not closable by itself: the close button and Escape ask first when there are unsaved changes. -->
    <p-dialog [header]="isEdit() ? ls.t().edit_product : ls.t().add_product" [visible]="dialogVisible()" [closable]="false" [closeOnEscape]="false"
      ariaLabelledBy="product-dialog-title" [modal]="true" [style]="{width: '500px'}" [breakpoints]="{'768px': '90vw'}">
      <ng-template #header>
        <span id="product-dialog-title" class="p-dialog-title">{{ isEdit() ? ls.t().edit_product : ls.t().add_product }}</span>
        <p-button icon="pi pi-times" [rounded]="true" [text]="true" severity="secondary" [ariaLabel]="ls.t().close" (onClick)="requestCloseDialog()"></p-button>
      </ng-template>
      <form [formGroup]="productForm" (ngSubmit)="saveProduct()" class="flex flex-col gap-4 mt-2">
        <div class="flex flex-col gap-2">
          <label for="name">{{ ls.t().product_name }}</label>
          <input pInputText id="name" formControlName="name" class="w-full" />
        </div>

        <div class="flex flex-col gap-2">
          <label for="description">{{ ls.t().product_description }}</label>
          <input pInputText id="description" formControlName="description" class="w-full" />
        </div>

        <div class="flex flex-col gap-2">
          <label for="category">{{ ls.t().product_category }}</label>
          <p-select inputId="category" formControlName="categoryId" [options]="categoryOptions()" optionLabel="label" optionValue="value"
            class="w-full" appendTo="body"></p-select>
        </div>

        <div class="flex flex-col gap-2">
          <span id="picture-label">{{ ls.t().product_picture }}</span>
          <div class="flex items-center gap-3">
            @if (imagePreview(); as preview) {
              <img [src]="preview | resolveApiUrl" [alt]="ls.t().product_picture" width="64" height="64" class="w-16 h-16 rounded-xl object-cover" />
            } @else {
              <span class="w-16 h-16 rounded-xl grid place-items-center bg-surface-100 dark:bg-surface-800 text-surface-500" aria-hidden="true">
                <i class="pi pi-image"></i>
              </span>
            }
            <input #pictureInput type="file" accept="image/jpeg,image/png,image/webp" class="hidden" id="picture"
              aria-labelledby="picture-label" (change)="onPictureSelected($event); pictureInput.value = ''" />
            <p-button type="button" icon="pi pi-upload" [label]="imagePreview() ? ls.t().change_product_picture : ls.t().choose_product_picture"
              [outlined]="true" (onClick)="pictureInput.click()"></p-button>
            @if (imagePreview()) {
              <p-button type="button" icon="pi pi-trash" severity="danger" [text]="true" [rounded]="true"
                (onClick)="removePicture()" [ariaLabel]="ls.t().remove_picture"></p-button>
            }
          </div>
          <small class="text-surface-500 dark:text-surface-400">{{ ls.t().product_picture_hint }}</small>
        </div>

        <div class="flex flex-col gap-2">
          <label for="price">{{ ls.t().price }}</label>
          <p-input-number id="price" formControlName="price" mode="currency" currency="EUR" locale="nl-NL" class="w-full" [min]="0"></p-input-number>
        </div>

        <div class="flex items-center gap-3">
          <p-toggle-switch inputId="trackStock" formControlName="trackStock"></p-toggle-switch>
          <div class="flex flex-col">
            <label for="trackStock">{{ ls.t().track_stock }}</label>
            <small class="text-surface-500 dark:text-surface-400">{{ ls.t().track_stock_hint }}</small>
          </div>
        </div>

        @if (trackStock()) {
          <div class="flex flex-col gap-2">
            <label for="stock">{{ ls.t().stock }}</label>
            <p-input-number id="stock" formControlName="stock" class="w-full" [min]="0" [showButtons]="true"></p-input-number>
          </div>
        }

        <div class="flex items-center gap-3">
          <p-toggle-switch id="enableLeaderboard" formControlName="enableLeaderboard"></p-toggle-switch>
          <label for="enableLeaderboard">{{ ls.t().enable_leaderboard }}</label>
        </div>
      </form>
      
      <ng-template #footer>
        @if (isEdit()) {
          <p-button [label]="ls.t().view_livedisplay" icon="pi pi-external-link" [text]="true" severity="info" (onClick)="openLiveDisplay()"></p-button>
        }
        <p-button [label]="ls.t().cancel" icon="pi pi-times" [text]="true" severity="secondary" (onClick)="requestCloseDialog()"></p-button>
        <p-button [label]="ls.t().save" icon="pi pi-check" (onClick)="saveProduct()" [loading]="saving()" [disabled]="productForm.invalid"></p-button>
      </ng-template>
    </p-dialog>
  `,
  styles: ``,
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [ConfirmationService],
  host: {
    '(document:keydown.escape)': 'onEscape()',
    '(window:beforeunload)': 'onBeforeUnload($event)',
  },
})
export default class ProductsComponent implements OnInit, OnDestroy, HasUnsavedChanges {
  private readonly productService = inject(ProductService);
  private readonly categoryService = inject(ProductCategoryService);
  private readonly fb = inject(FormBuilder);
  private readonly messageService = inject(MessageService);
  private readonly confirmationService = inject(ConfirmationService);
  ls = inject(LanguageService);

  products = signal<ProductDto[]>([]);
  totalRecords = signal<number>(0);
  loading = signal<boolean>(false);
  dialogVisible = signal<boolean>(false);
  private confirmingClose = false;
  isEdit = signal<boolean>(false);
  editingProductId = signal<string | null>(null);
  saving = signal<boolean>(false);
  deletingProductId = signal<string | null>(null);

  productForm = this.fb.nonNullable.group({
    name: ['', Validators.required],
    description: [''],
    price: [0, [Validators.required, Validators.min(0)]],
    stock: [0, [Validators.required, Validators.min(0)]],
    enableLeaderboard: [true],
    trackStock: [true],
    categoryId: ['']
  });

  readonly maxCategoryName = MAX_CATEGORY_NAME;
  readonly categories = signal<ProductCategoryDto[]>([]);
  readonly savingCategory = signal(false);
  readonly newCategoryName = new FormControl('', { nonNullable: true, validators: [Validators.maxLength(MAX_CATEGORY_NAME)] });
  readonly renamingCategory = signal<ProductCategoryDto | null>(null);
  readonly renameCategoryName = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(MAX_CATEGORY_NAME)] });

  /** "Geen categorie" (empty) and the categories, for the product form. */
  readonly categoryOptions = computed(() => [
    { label: this.ls.t().no_category, value: '' },
    ...this.categories().map(c => ({ label: c.name, value: c.id }))
  ]);

  readonly productCountByCategory = computed(() => {
    const counts = new Map<string, number>();
    for (const product of this.products()) {
      if (product.categoryId) {
        counts.set(product.categoryId, (counts.get(product.categoryId) ?? 0) + 1);
      }
    }
    return counts;
  });

  /** The picture shown in the form: the chosen file, or the product's current picture. */
  readonly imagePreview = signal<string | null>(null);
  /** A new picture to upload after saving. */
  private imageFile: File | null = null;
  /** The product had a picture and the admin removed it. */
  private imageRemoved = false;
  /** The product being edited has a picture on the server. */
  private editingHadImage = false;
  private objectUrl: string | null = null;

  /** Whether the form tracks stock; the stock field only shows then. */
  readonly trackStock = toSignal(this.productForm.controls.trackStock.valueChanges, { initialValue: true });

  ngOnInit(): void {
    this.loadProducts();
    this.loadCategories();
  }

  ngOnDestroy(): void {
    this.revokeObjectUrl();
  }

  loadCategories(): void {
    this.categoryService.getAll().subscribe({
      next: categories => this.categories.set([...categories].sort((a, b) => a.sortOrder - b.sortOrder)),
      error: () => this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().load_failed })
    });
  }

  addCategory(): void {
    const name = this.newCategoryName.value.trim();
    if (!name || this.newCategoryName.invalid || this.savingCategory()) return;
    this.savingCategory.set(true);
    this.categoryService.create(name).pipe(finalize(() => this.savingCategory.set(false))).subscribe({
      next: category => {
        this.categories.update(list => [...list, category]);
        this.newCategoryName.reset();
      },
      error: (err: HttpErrorResponse) => this.categoryError(err)
    });
  }

  openRenameCategory(category: ProductCategoryDto): void {
    this.renameCategoryName.setValue(category.name);
    this.renamingCategory.set(category);
  }

  saveRenameCategory(): void {
    const category = this.renamingCategory();
    const name = this.renameCategoryName.value.trim();
    if (!category || !name || this.renameCategoryName.invalid || this.savingCategory()) return;
    this.savingCategory.set(true);
    this.categoryService.rename(category.id, name).pipe(finalize(() => this.savingCategory.set(false))).subscribe({
      next: renamed => {
        this.categories.update(list => list.map(c => (c.id === renamed.id ? renamed : c)));
        this.products.update(list => list.map(p => (p.categoryId === renamed.id ? { ...p, categoryName: renamed.name } : p)));
        this.renamingCategory.set(null);
      },
      error: (err: HttpErrorResponse) => this.categoryError(err)
    });
  }

  /** Moves a category one place up (-1) or down (1) on the POS. */
  moveCategory(category: ProductCategoryDto, direction: -1 | 1): void {
    const list = [...this.categories()];
    const index = list.findIndex(c => c.id === category.id);
    const target = index + direction;
    if (index < 0 || target < 0 || target >= list.length || this.savingCategory()) return;
    [list[index], list[target]] = [list[target], list[index]];
    const previous = this.categories();
    this.categories.set(list);
    this.savingCategory.set(true);
    this.categoryService.reorder(list.map(c => c.id)).pipe(finalize(() => this.savingCategory.set(false))).subscribe({
      next: ordered => this.categories.set(ordered),
      error: () => {
        this.categories.set(previous);
        this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().update_failed });
      }
    });
  }

  confirmDeleteCategory(category: ProductCategoryDto): void {
    this.confirmationService.confirm({
      message: this.ls.translate('confirm_delete_category', { name: category.name }),
      header: this.ls.t().confirm_delete_title,
      icon: 'pi pi-exclamation-triangle',
      acceptButtonStyleClass: 'p-button-danger',
      accept: () => this.deleteCategory(category)
    });
  }

  deleteCategory(category: ProductCategoryDto): void {
    this.categoryService.delete(category.id).subscribe({
      next: () => {
        this.categories.update(list => list.filter(c => c.id !== category.id));
        this.products.update(list => list.map(p => (p.categoryId === category.id ? { ...p, categoryId: null, categoryName: null } : p)));
      },
      error: () => this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().delete_failed })
    });
  }

  private categoryError(err: HttpErrorResponse): void {
    const detail = err.status === 409 && typeof err.error?.detail === 'string' ? err.error.detail : this.ls.t().update_failed;
    this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail });
  }

  onPictureSelected(event: Event): void {
    const file = (event.target as HTMLInputElement).files?.[0];
    if (!file) return;
    if (!file.type.startsWith('image/') || /hei[cf]/i.test(file.type)) {
      this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().product_picture_type });
      return;
    }
    if (file.size > MAX_IMAGE_BYTES) {
      this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().product_picture_too_large });
      return;
    }
    this.revokeObjectUrl();
    this.imageFile = file;
    this.imageRemoved = false;
    this.objectUrl = URL.createObjectURL(file);
    this.imagePreview.set(this.objectUrl);
  }

  removePicture(): void {
    this.revokeObjectUrl();
    this.imageFile = null;
    this.imageRemoved = true;
    this.imagePreview.set(null);
  }

  private resetPicture(product: ProductDto | null): void {
    this.revokeObjectUrl();
    this.imageFile = null;
    this.imageRemoved = false;
    this.editingHadImage = !!product?.imageUrl;
    this.imagePreview.set(product?.imageUrl ?? null);
  }

  private revokeObjectUrl(): void {
    if (this.objectUrl) {
      URL.revokeObjectURL(this.objectUrl);
      this.objectUrl = null;
    }
  }

  /** Uploads or removes the picture after the product itself was saved. */
  private savePicture(productId: string): Observable<unknown> {
    if (this.imageFile) {
      return this.productService.uploadImage(productId, this.imageFile);
    }
    if (this.imageRemoved && this.editingHadImage) {
      return this.productService.deleteImage(productId);
    }
    return of(null);
  }

  loadProducts(): void {
    this.loading.set(true);
    this.productService.getProducts().subscribe({
      next: (data) => {
        const paginatedData = data as PaginatedProducts;
        this.products.set(paginatedData.items);
        this.totalRecords.set(paginatedData.totalCount);
        this.loading.set(false);
      },
      error: () => {
        this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().load_failed });
        this.loading.set(false);
      }
    });
  }

  openCreateDialog(): void {
    this.isEdit.set(false);
    this.editingProductId.set(null);
    this.productForm.reset({
      name: '',
      description: '',
      price: 0,
      stock: 0,
      enableLeaderboard: true,
      trackStock: true,
      categoryId: ''
    });
    this.resetPicture(null);
    this.dialogVisible.set(true);
  }

  openEditDialog(product: ProductDto): void {
    this.isEdit.set(true);
    this.editingProductId.set(product.id);
    this.productForm.patchValue({
      name: product.name,
      description: product.description ?? '',
      price: product.price,
      stock: product.stock,
      enableLeaderboard: product.enableLeaderboard,
      trackStock: product.trackStock !== false,
      categoryId: product.categoryId ?? ''
    });
    this.productForm.markAsPristine();
    this.resetPicture(product);
    this.dialogVisible.set(true);
  }

  /** The product dialog is open with a change that wasn't saved (a field or the picture). */
  hasUnsavedChanges(): boolean {
    return this.dialogVisible() && (this.productForm.dirty || this.imageFile !== null || this.imageRemoved);
  }

  /** Cancel, the close button and Escape: closes the dialog, after "Wijzigingen weggooien?" when something changed. */
  requestCloseDialog(): void {
    if (!this.hasUnsavedChanges()) {
      this.dialogVisible.set(false);
      return;
    }
    if (this.confirmingClose) return;
    this.confirmingClose = true;
    const t = this.ls.t();
    this.confirmationService.confirm({
      header: t.unsaved_title,
      message: t.unsaved_message,
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: t.unsaved_discard,
      rejectLabel: t.unsaved_stay,
      acceptButtonStyleClass: 'p-button-danger',
      rejectButtonStyleClass: 'p-button-text p-button-secondary',
      accept: () => {
        this.confirmingClose = false;
        this.dialogVisible.set(false);
        this.resetPicture(null);
      },
      reject: () => (this.confirmingClose = false),
    });
  }

  onEscape(): void {
    // While "Wijzigingen weggooien?" shows, Escape closes that question (keeping the dialog), not the dialog.
    if (this.dialogVisible() && !this.confirmingClose) this.requestCloseDialog();
  }

  onBeforeUnload(event: BeforeUnloadEvent): void {
    warnBeforeUnload(event, this.hasUnsavedChanges());
  }

  openLiveDisplay(): void {
    const id = this.editingProductId();
    if (id) {
      window.open(`/leaderboard/livedisplay/${id}`, '_blank');
    }
  }

  saveProduct(): void {
    if (this.productForm.invalid || this.saving()) return;

    this.saving.set(true);
    const { categoryId, ...formValue } = this.productForm.getRawValue();
    const editingId = this.isEdit() ? this.editingProductId() : null;

    const save$: Observable<string> = editingId
      ? this.productService.updateProduct(editingId, {
          id: editingId,
          ...formValue,
          description: formValue.description || null,
          categoryId: categoryId || NO_CATEGORY_ID
        } satisfies ProductUpdateDto).pipe(map(() => editingId))
      : this.productService.createProduct({
          ...formValue,
          description: formValue.description || null,
          categoryId: categoryId || null
        } satisfies ProductCreateDto).pipe(map(created => created.id));

    let saved = false;
    save$.pipe(
      switchMap(id => {
        saved = true;
        return this.savePicture(id);
      }),
      finalize(() => this.saving.set(false))
    ).subscribe({
      next: () => {
        this.messageService.add({
          severity: 'success', summary: this.ls.t().success,
          detail: editingId ? this.ls.t().product_updated : this.ls.t().product_added
        });
        this.dialogVisible.set(false);
        this.resetPicture(null);
        this.loadProducts();
      },
      error: (err: HttpErrorResponse) => {
        if (saved) {
          // The product is saved; only the picture failed (e.g. an unreadable file).
          const detail = err.status === 400 && typeof err.error === 'string' ? err.error : this.ls.t().product_picture_failed;
          this.messageService.add({ severity: 'warn', summary: this.ls.t().error, detail });
          this.dialogVisible.set(false);
          this.loadProducts();
          return;
        }
        const detail = err.status === 409 && typeof err.error?.detail === 'string'
          ? err.error.detail
          : editingId ? this.ls.t().update_failed : this.ls.t().load_failed;
        this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail });
      }
    });
  }

  confirmDelete(product: ProductDto): void {
    this.confirmationService.confirm({
      message: this.ls.translate('confirm_delete_product', { name: product.name }),
      header: this.ls.t().confirm_delete_title,
      icon: 'pi pi-exclamation-triangle',
      acceptButtonStyleClass: 'p-button-danger',
      accept: () => {
        this.deleteProduct(product.id);
      }
    });
  }

  deleteProduct(id: string): void {
    this.deletingProductId.set(id);
    this.productService.deleteProduct(id)
      .pipe(finalize(() => this.deletingProductId.set(null)))
      .subscribe({
        next: () => {
          this.messageService.add({ severity: 'success', summary: this.ls.t().success, detail: this.ls.t().product_deleted });
          this.loadProducts();
        },
        error: () => {
          this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail: this.ls.t().delete_failed });
        }
      });
  }
}
