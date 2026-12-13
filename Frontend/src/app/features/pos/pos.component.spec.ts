import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { of, throwError } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { MessageService } from 'primeng/api';
import { vi } from 'vitest';
import { Router } from '@angular/router';
import PosComponent, { ALL_PRODUCTS, UNCATEGORIZED, frequentFirst, orderByCategory, KIOSK_RESET_MS, KIOSK_SCREENSAVER_MS } from './pos.component';
import { WakeLockService } from '../../core/services/wake-lock.service';
import { OrderService } from '../orders/services/order.service';
import { AuthService } from '../../core/auth/auth.service';
import { AchievementPopupService } from '../achievements/services/achievement-popup.service';
import { OnboardingService } from '../onboarding/onboarding.service';

describe('PosComponent', () => {
  let component: PosComponent;
  let orderService: { initialize: ReturnType<typeof vi.fn>; submit: ReturnType<typeof vi.fn>; undo: ReturnType<typeof vi.fn> };
  let messageService: { add: ReturnType<typeof vi.fn> };
  let currentUser: ReturnType<typeof signal<any>>;

  const products = [
    { id: 'p1', name: 'Biertje', price: 1.5 },
    { id: 'p2', name: 'Fris', price: 1.0 },
  ];
  const users = [
    { id: 'u1', userName: 'alice', fullName: 'Alice de Vries' },
    { id: 'u2', userName: 'bob', fullName: 'Bob Janssen' },
    { id: 'me', userName: 'ricardo', fullName: 'Ricardo' },
  ];

  function create(options: { render?: boolean } = {}) {
    TestBed.configureTestingModule({
      imports: [PosComponent],
      providers: [
        { provide: OrderService, useValue: orderService },
        { provide: MessageService, useValue: messageService },
        { provide: AuthService, useValue: { currentUser, refreshCurrentUser: vi.fn() } },
        { provide: AchievementPopupService, useValue: { checkUnseenAchievements: vi.fn() } },
        { provide: OnboardingService, useValue: { get: vi.fn(() => of({ hasPasskey: true, hasPush: true, hasProfilePicture: true, hasCalendarFeed: true, dismissed: false })), dismiss: vi.fn(() => of(void 0)) } },
      ],
    });
    if (!options.render) {
      TestBed.overrideComponent(PosComponent, { set: { template: '' } });
    }
    const fixture = TestBed.createComponent(PosComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(() => {
    orderService = {
      initialize: vi.fn(() => of({ products, users })),
      submit: vi.fn(() => of(void 0)),
      undo: vi.fn(() => of(void 0)),
    };
    messageService = { add: vi.fn() };
    currentUser = signal<any>({ id: 'me', roles: ['User'] });
  });

  it('preselects and lists the current user first', () => {
    create();
    expect(component.selectedUsers()).toEqual(['me']);
    expect(component.visibleUsers()[0].id).toBe('me');
  });

  it('does not preselect anyone for a kiosk account', () => {
    currentUser.set({ id: 'me', roles: ['Kiosk'] });
    create();
    expect(component.selectedUsers()).toEqual([]);
  });

  it('filters people by full name or username', () => {
    create();
    component.userQuery.set('JANS');
    expect(component.visibleUsers().map(u => u.id)).toEqual(['u2']);
    component.userQuery.set('alice');
    expect(component.visibleUsers().map(u => u.id)).toEqual(['u1']);
  });

  it('has no summary until a product and a person are selected', () => {
    create();
    expect(component.summary()).toBeNull();
    expect(component.canSubmit()).toBe(false);
    component.toggleProduct('p1');
    expect(component.canSubmit()).toBe(true);
  });

  it('computes the price per person and total without split', () => {
    create();
    component.toggleProduct('p1');
    component.toggleProduct('p2');
    component.toggleUser('u1');
    component.changeAmount(1);
    expect(component.summary()).toEqual({ perUser: 5, total: 10 });
  });

  it('rounds split shares up to the cent like the backend', () => {
    create();
    component.toggleProduct('p2');
    component.toggleUser('u1');
    component.toggleUser('u2');
    component.split.set(true);
    // €1,00 / 3 = €0,34 each
    expect(component.summary()).toEqual({ perUser: 0.34, total: 1.02 });
  });

  it('turns split off when fewer than two people remain', () => {
    create();
    component.toggleUser('u1');
    component.split.set(true);
    component.toggleUser('u1');
    expect(component.canSplit()).toBe(false);
    expect(component.split()).toBe(false);
  });

  it('clamps the amount to a whole number between 1 and 99', () => {
    create();
    component.setAmount('2.7');
    expect(component.amount()).toBe(2);
    component.setAmount('');
    expect(component.amount()).toBe(1);
    component.setAmount('500');
    expect(component.amount()).toBe(99);
    component.setAmount('abc');
    expect(component.amount()).toBe(1);
    component.changeAmount(-1);
    expect(component.amount()).toBe(1);
  });

  it('does not let guests order', () => {
    currentUser.set({ id: 'me', roles: ['Guest'] });
    create();
    component.toggleProduct('p1');
    component.submitOrder();
    expect(orderService.submit).not.toHaveBeenCalled();
  });

  it('does not let read-only review accounts order', () => {
    currentUser.set({ id: 'me', roles: ['Reviewer'], readOnly: true });
    create();
    component.toggleProduct('p1');
    component.submitOrder();
    expect(component.isReadOnly()).toBe(true);
    expect(orderService.submit).not.toHaveBeenCalled();
  });

  it('submits the order and resets the form', () => {
    create();
    component.toggleProduct('p1');
    component.toggleUser('u1');
    component.split.set(true);
    component.changeAmount(2);
    component.userQuery.set('ali');

    component.submitOrder();

    expect(orderService.submit).toHaveBeenCalledWith({ products: ['p1'], users: ['me', 'u1'], amount: 3, split: true }, expect.any(String));
    expect(component.selectedProducts()).toEqual([]);
    expect(component.selectedUsers()).toEqual(['me']);
    expect(component.amount()).toBe(1);
    expect(component.split()).toBe(false);
    expect(component.userQuery()).toBe('');
  });

  it('keeps the selection when ordering fails', () => {
    orderService.submit.mockReturnValue(throwError(() => new Error('boom')));
    vi.spyOn(console, 'error').mockImplementation(() => {});
    create();
    component.toggleProduct('p1');
    component.submitOrder();
    expect(component.selectedProducts()).toEqual(['p1']);
    expect(component.isSubmitting()).toBe(false);
    expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error' }));
  });

  describe('idempotency key', () => {
    const keyOfCall = (n: number) => orderService.submit.mock.calls[n][1] as string;

    beforeEach(() => vi.spyOn(console, 'error').mockImplementation(() => {}));

    it('sends the same key again when the same order is retried after a lost answer', () => {
      orderService.submit.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 0 })));
      create();
      component.toggleProduct('p1');
      component.submitOrder();
      component.submitOrder();

      expect(orderService.submit).toHaveBeenCalledTimes(2);
      expect(keyOfCall(1)).toBe(keyOfCall(0));
    });

    it('uses a new key once the order changes', () => {
      orderService.submit.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 503 })));
      create();
      component.toggleProduct('p1');
      component.submitOrder();
      component.changeAmount(1);
      component.submitOrder();

      expect(keyOfCall(1)).not.toBe(keyOfCall(0));
    });

    it('uses a new key after a refusal or a success', () => {
      orderService.submit.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 400 })));
      create();
      component.toggleProduct('p1');
      component.submitOrder();
      component.submitOrder();
      component.toggleProduct('p1');
      component.submitOrder();

      expect(new Set([keyOfCall(0), keyOfCall(1), keyOfCall(2)]).size).toBe(3);
    });
  });

  it('shows the reason when the API refuses the order (e.g. not enough saldo)', () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    orderService.submit.mockReturnValue(throwError(() => new HttpErrorResponse({
      status: 409, error: { detail: 'Onvoldoende saldo: Ricardo zou onder het minimum komen.' }
    })));
    create();
    component.toggleProduct('p1');
    component.submitOrder();

    expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({
      severity: 'error', detail: 'Onvoldoende saldo: Ricardo zou onder het minimum komen.'
    }));
  });

  it('renders one pay section with the total in the order button', () => {
    const fixture = create({ render: true });
    component.toggleProduct('p1');
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelectorAll('.pos-pay')).toHaveLength(1);
    expect(el.querySelector('.pos-pay .order-btn')?.textContent).toContain('1.50');
  });

  describe('frequently ordered products', () => {
    it('puts them first, in their order, and keeps the rest as sorted by the API', () => {
      const list = [{ id: 'a' }, { id: 'b' }, { id: 'c' }, { id: 'd' }] as any[];
      expect(frequentFirst(list, ['c', 'x', 'a']).map(p => p.id)).toEqual(['c', 'a', 'b', 'd']);
      expect(frequentFirst(list, []).map(p => p.id)).toEqual(['a', 'b', 'c', 'd']);
    });

    it('marks them with a star on the tile', () => {
      orderService.initialize.mockReturnValue(of({ products, users, frequentProductIds: ['p2'] }));
      const fixture = create({ render: true });
      const el: HTMLElement = fixture.nativeElement;

      expect(component.products().map(p => p.id)).toEqual(['p2', 'p1']);
      const tiles = el.querySelectorAll('.product-tile');
      expect(tiles[0].querySelector('.frequent-badge')).not.toBeNull();
      expect(tiles[1].querySelector('.frequent-badge')).toBeNull();
    });
  });

  describe('undo', () => {
    afterEach(() => vi.useRealTimers());

    it('offers undo after ordering and undoes the placed orders', () => {
      vi.useFakeTimers();
      orderService.submit.mockReturnValue(of({ orderIds: ['o1', 'o2'], undoUntil: new Date(Date.now() + 120_000).toISOString() }));
      const fixture = create({ render: true });
      component.toggleProduct('p1');
      component.changeAmount(1);
      component.submitOrder();
      fixture.detectChanges();

      expect(component.lastOrder()).toEqual({ orderIds: ['o1', 'o2'], label: '2× Biertje besteld' });
      const button = (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.undo-btn');
      expect(button?.textContent).toContain('Ongedaan maken');

      button!.click();

      expect(orderService.undo).toHaveBeenCalledWith(['o1', 'o2']);
      expect(component.lastOrder()).toBeNull();
      expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({ detail: 'Bestelling ongedaan gemaakt' }));
    });

    it('hides the undo button after a few seconds', () => {
      vi.useFakeTimers();
      orderService.submit.mockReturnValue(of({ orderIds: ['o1'], undoUntil: new Date(Date.now() + 120_000).toISOString() }));
      create();
      component.toggleProduct('p1');
      component.submitOrder();
      expect(component.lastOrder()).not.toBeNull();

      vi.advanceTimersByTime(10_001);

      expect(component.lastOrder()).toBeNull();
    });

    it('offers no undo for an older API or an expired deadline', () => {
      create();
      component.toggleProduct('p1');
      component.submitOrder();
      expect(component.lastOrder()).toBeNull();

      orderService.submit.mockReturnValue(of({ orderIds: ['o1'], undoUntil: new Date(Date.now() - 1000).toISOString() }));
      component.toggleProduct('p1');
      component.submitOrder();
      expect(component.lastOrder()).toBeNull();
    });

    it('reports a failed undo', () => {
      vi.spyOn(console, 'error').mockImplementation(() => {});
      orderService.submit.mockReturnValue(of({ orderIds: ['o1'], undoUntil: new Date(Date.now() + 120_000).toISOString() }));
      orderService.undo.mockReturnValue(throwError(() => new Error('403')));
      create();
      component.toggleProduct('p1');
      component.submitOrder();

      component.undoLastOrder();

      expect(component.lastOrder()).toBeNull();
      expect(component.isUndoing()).toBe(false);
      expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({ detail: 'Ongedaan maken mislukt' }));
    });
  });

  describe('kiosk', () => {
    let navigate: ReturnType<typeof vi.fn>;
    let release: ReturnType<typeof vi.fn>;
    let acquire: ReturnType<typeof vi.fn>;

    beforeEach(() => {
      vi.useFakeTimers();
      currentUser.set({ id: 'kiosk', roles: ['Kiosk'] });
      navigate = vi.fn(() => Promise.resolve(true));
      release = vi.fn();
      acquire = vi.fn(() => release);
      TestBed.configureTestingModule({
        providers: [
          { provide: Router, useValue: { navigate } },
          { provide: WakeLockService, useValue: { acquire } },
        ],
      });
    });

    afterEach(() => vi.useRealTimers());

    function selectSomething() {
      component.toggleProduct('p1');
      component.toggleUser('u1');
      component.changeAmount(2);
      component.userQuery.set('ali');
    }

    it('clears the selection for the next person after a minute without a touch', () => {
      create();
      selectSomething();

      vi.advanceTimersByTime(KIOSK_RESET_MS);

      expect(component.selectedProducts()).toEqual([]);
      expect(component.selectedUsers()).toEqual([]);
      expect(component.amount()).toBe(1);
      expect(component.userQuery()).toBe('');
      expect(navigate).not.toHaveBeenCalled();
    });

    it('restarts the idle time on every touch', () => {
      create();
      selectSomething();

      vi.advanceTimersByTime(KIOSK_RESET_MS - 1000);
      component.noteActivity();
      vi.advanceTimersByTime(KIOSK_RESET_MS - 1000);

      expect(component.selectedProducts()).toEqual(['p1']);
    });

    it('shows the live display as a screensaver after two minutes', () => {
      create();

      vi.advanceTimersByTime(KIOSK_SCREENSAVER_MS);

      expect(navigate).toHaveBeenCalledWith(['/leaderboard/livedisplay'], { queryParams: { kiosk: 1 } });
    });

    it('keeps the screen on while the POS is open', () => {
      const fixture = create();
      expect(acquire).toHaveBeenCalledTimes(1);

      fixture.destroy();

      expect(release).toHaveBeenCalled();
    });

    it('does nothing for a member account', () => {
      currentUser.set({ id: 'me', roles: ['User'] });
      create();
      component.toggleProduct('p1');

      vi.advanceTimersByTime(KIOSK_SCREENSAVER_MS);

      expect(component.selectedProducts()).toEqual(['p1']);
      expect(navigate).not.toHaveBeenCalled();
      expect(acquire).not.toHaveBeenCalled();
    });
  });

  describe('categories and pictures', () => {
    const categories = [
      { id: 'fris', name: 'Fris', sortOrder: 1 },
      { id: 'bier', name: 'Bier', sortOrder: 0 },
    ];
    const grouped = [
      { id: 'cola', name: 'Cola', price: 1, categoryId: 'fris' },
      { id: 'chips', name: 'Chips', price: 1 },
      { id: 'pils', name: 'Pils', price: 1.5, categoryId: 'bier', imageUrl: '/api/v1/blob/product/image/x' },
      { id: 'ijs', name: 'IJsthee', price: 1, categoryId: 'fris' },
    ];

    it('orders products by category, keeps their order within one and puts the rest last', () => {
      const sorted = [...categories].sort((a, b) => a.sortOrder - b.sortOrder);
      expect(orderByCategory(grouped as any, sorted).map(p => p.id)).toEqual(['pils', 'cola', 'ijs', 'chips']);
    });

    it('shows chips in category order with "Overig" last, and filters with frequent products first', () => {
      orderService.initialize.mockReturnValue(of({ products: grouped, users, categories, frequentProductIds: ['ijs'] }));
      create();

      expect(component.categoryChips().map(c => c.key)).toEqual(['bier', 'fris', UNCATEGORIZED]);
      expect(component.activeCategory()).toBe(ALL_PRODUCTS);
      expect(component.visibleProducts().map(p => p.id)).toEqual(['ijs', 'pils', 'cola', 'chips']);

      component.selectCategory('fris');
      expect(component.visibleProducts().map(p => p.id)).toEqual(['ijs', 'cola']);
      component.selectCategory(UNCATEGORIZED);
      expect(component.visibleProducts().map(p => p.id)).toEqual(['chips']);
    });

    it('keeps the selection across categories and counts it per chip', () => {
      orderService.initialize.mockReturnValue(of({ products: grouped, users, categories }));
      create();

      component.selectCategory('bier');
      component.toggleProduct('pils');
      component.selectCategory('fris');
      component.toggleProduct('cola');

      expect(component.selectedCountByCategory().get('bier')).toBe(1);
      expect(component.summary()).toEqual({ perUser: 2.5, total: 2.5 });
    });

    it('shows no chips without categories (older APIs) or with a single group', () => {
      create();
      expect(component.categoryChips()).toEqual([]);
      expect(component.visibleProducts().map(p => p.id)).toEqual(['p1', 'p2']);
    });

    it('renders the chip bar and lazy pictures with the product name as alt text', async () => {
      orderService.initialize.mockReturnValue(of({ products: grouped, users, categories }));
      const fixture = create({ render: true });
      await fixture.whenStable();
      fixture.detectChanges();
      const el: HTMLElement = fixture.nativeElement;

      const chips = Array.from(el.querySelectorAll('.category-chip')).map(c => c.textContent?.trim());
      expect(chips).toEqual(['Alles', 'Bier', 'Fris', 'Overig']);
      const img = el.querySelector<HTMLImageElement>('img.product-img')!;
      expect(img.alt).toBe('Pils');
      expect(img.getAttribute('loading')).toBe('lazy');
      expect(el.querySelectorAll('img.product-img').length).toBe(1);

      (el.querySelectorAll<HTMLButtonElement>('.category-chip')[2]).click();
      fixture.detectChanges();
      expect(el.querySelectorAll('.product-tile').length).toBe(2);
      expect(el.querySelectorAll('.category-chip')[2].getAttribute('aria-pressed')).toBe('true');
    });
  });
});
