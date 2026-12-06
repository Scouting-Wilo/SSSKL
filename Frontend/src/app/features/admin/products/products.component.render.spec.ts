import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { MessageService } from 'primeng/api';
import { vi } from 'vitest';
import ProductsComponent from './products.component';
import { ProductService } from '../../pos/services/product.service';
import { LanguageService } from '../../../core/services/language.service';

describe('ProductsComponent (rendered, mobile layout)', () => {
  const row: any = { id: 'p1', name: 'Cola', description: 'Koud', price: 1.5, stock: 10, enableLeaderboard: true };
  const low: any = { id: 'p2', name: 'Bier', price: 1, stock: 2, enableLeaderboard: true, trackStock: true, isLowStock: true };
  const empty: any = { id: 'p3', name: 'Chips', price: 1, stock: 0, enableLeaderboard: true, trackStock: true, isLowStock: true };
  const untracked: any = { id: 'p4', name: 'Water', price: 0, stock: 0, enableLeaderboard: false, trackStock: false };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ProductsComponent, NoopAnimationsModule],
      providers: [
        provideRouter([]),
        { provide: MessageService, useValue: { add: vi.fn() } },
        { provide: ProductService, useValue: { getProducts: vi.fn(() => of({ items: [row, low, empty, untracked], totalCount: 4 })) } },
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
    expect(labels).toEqual(['product_name', 'product_description', 'price', 'stock', 'leaderboard', 'actions'].map((k) => t[k]));
  });

  it('flags low stock and shows untracked stock', async () => {
    const fixture = TestBed.createComponent(ProductsComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const rows = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('tbody tr'));
    const stockCell = (i: number) => rows[i].querySelectorAll('td')[3].textContent ?? '';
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
});
