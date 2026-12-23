import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { of, throwError } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { vi } from 'vitest';
import { Router, provideRouter } from '@angular/router';
import PosComponent, { ALL_PRODUCTS, UNCATEGORIZED, frequentFirst, orderByCategory, KIOSK_RESET_MS, KIOSK_SCREENSAVER_MS } from './pos.component';
import { WakeLockService } from '../../core/services/wake-lock.service';
import { EmbeddedService } from '../../core/services/embedded.service';
import { OfflineOrderQueueService, RETRY_DELAYS_MS } from './services/offline-order-queue.service';
import { OrderService } from '../orders/services/order.service';
import { AuthService } from '../../core/auth/auth.service';
import { LanguageService } from '../../core/services/language.service';
import { AchievementPopupService } from '../achievements/services/achievement-popup.service';
import { OnboardingService } from '../onboarding/onboarding.service';
import { TodayService } from './services/today.service';
import { YearInReviewService } from '../year-in-review/services/year-in-review.service';

describe('PosComponent', () => {
  let component: PosComponent;
  let orderService: { initialize: ReturnType<typeof vi.fn>; submit: ReturnType<typeof vi.fn>; undo: ReturnType<typeof vi.fn> };
  let messageService: { add: ReturnType<typeof vi.fn> };
  let currentUser: ReturnType<typeof signal<any>>;
  let embedded: boolean;

  const products = [
    { id: 'p1', name: 'Biertje', price: 1.5 },
    { id: 'p2', name: 'Fris', price: 1.0 },
  ];
  const users = [
    { id: 'u1', userName: 'alice', fullName: 'Alice de Vries' },
    { id: 'u2', userName: 'bob', fullName: 'Bob Janssen' },
    { id: 'me', userName: 'ricardo', fullName: 'Ricardo' },
  ];

  function create(options: { render?: boolean; today?: object; onboarding?: object } = {}) {
    TestBed.configureTestingModule({
      imports: [PosComponent],
      providers: [
        provideRouter([]),
        { provide: YearInReviewService, useValue: { status: signal(null), refreshStatus: vi.fn() } },
        { provide: OrderService, useValue: orderService },
        { provide: MessageService, useValue: messageService },
        { provide: AuthService, useValue: { currentUser, isAuthenticated: () => true, refreshCurrentUser: vi.fn() } },
        ConfirmationService,
        { provide: EmbeddedService, useValue: { isEmbedded: embedded, notifyNative: vi.fn() } },
        { provide: AchievementPopupService, useValue: { checkUnseenAchievements: vi.fn() } },
        { provide: TodayService, useValue: { get: vi.fn(() => of(options.today ?? { date: '2026-12-18', events: [], openPolls: [] })) } },
        { provide: OnboardingService, useValue: { get: vi.fn(() => of(options.onboarding ?? { hasPasskey: true, hasPush: true, hasProfilePicture: true, hasCalendarFeed: true, dismissed: false })), dismiss: vi.fn(() => of(void 0)) } },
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
    localStorage.clear();
    embedded = false;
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

  describe('amount per product', () => {
    it('prices each product with its own amount', () => {
      create();
      component.toggleProduct('p1');
      component.toggleProduct('p2');
      component.changeProductAmount('p1', 1);
      expect(component.selectedProductRows().map(r => r.amount)).toEqual([2, 1]);
      // 2 × €1,50 + 1 × €1,00
      expect(component.summary()).toEqual({ perUser: 4, total: 4 });
    });

    it('sends productAmounts only when the amounts differ', () => {
      create();
      component.toggleProduct('p1');
      component.toggleProduct('p2');
      component.changeProductAmount('p1', 2);
      component.submitOrder();
      expect(orderService.submit).toHaveBeenCalledWith(
        { products: ['p1', 'p2'], users: ['me'], amount: 1, split: false, productAmounts: { p1: 3, p2: 1 } }, expect.any(String));
      expect(component.productAmounts().size).toBe(0);
    });

    it('sends one amount when every product has the same', () => {
      create();
      component.toggleProduct('p1');
      component.toggleProduct('p2');
      component.changeProductAmount('p1', 1);
      component.changeProductAmount('p2', 1);
      component.submitOrder();
      expect(orderService.submit).toHaveBeenCalledWith({ products: ['p1', 'p2'], users: ['me'], amount: 2, split: false }, expect.any(String));
    });

    it('hands the amount of the remaining product back to the single stepper', () => {
      create();
      component.toggleProduct('p1');
      component.toggleProduct('p2');
      component.changeProductAmount('p2', 3);
      component.toggleProduct('p1');
      expect(component.amount()).toBe(4);
      expect(component.productAmounts().size).toBe(0);
      expect(component.selectedProductRows()).toEqual([expect.objectContaining({ id: 'p2', amount: 4 })]);
    });

    it('keeps an amount per product within 1 and 99', () => {
      create();
      component.toggleProduct('p1');
      component.toggleProduct('p2');
      component.changeProductAmount('p1', -1);
      expect(component.selectedProductRows()[0].amount).toBe(1);
      component.changeProductAmount('p1', 500);
      expect(component.selectedProductRows()[0].amount).toBe(99);
    });

    it('shows a stepper per product instead of the single one', () => {
      const fixture = create({ render: true });
      component.toggleProduct('p1');
      component.toggleProduct('p2');
      fixture.detectChanges();
      const el: HTMLElement = fixture.nativeElement;
      expect(el.querySelectorAll('.stepper-sm').length).toBe(2);
      expect(el.querySelector('.stepper-input')).toBeNull();
      (el.querySelector('[aria-label="Meer Biertje"]') as HTMLButtonElement).click();
      fixture.detectChanges();
      expect(component.selectedProductRows()[0].amount).toBe(2);
    });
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

  it('labels low and sold-out stock, but not plenty or untracked products', () => {
    create();
    const product = (extra: object) => ({ id: 'x', name: 'X', price: 1, stock: 10, ...extra }) as any;
    expect(component.stockLabel(product({ stock: 3, isLowStock: true }))).toBe('Nog 3');
    expect(component.stockLabel(product({ stock: 0 }))).toBe('Op');
    expect(component.stockLabel(product({ stock: 10, isLowStock: false }))).toBeNull();
    expect(component.stockLabel(product({ stock: 0, trackStock: false }))).toBeNull();
  });

  describe('banners above the products', () => {
    const unfinished = { hasPasskey: false, hasPush: false, hasProfilePicture: false, hasCalendarFeed: false, dismissed: false };
    const poll = { id: 'poll1', title: 'Kamp 2027', deadline: null };
    const wrapperOf = (fixture: any, selector: string) => fixture.nativeElement.querySelector(selector)!.parentElement as HTMLElement;

    it('shows the onboarding card when nothing else is shown', () => {
      const fixture = create({ render: true, onboarding: unfinished });
      fixture.detectChanges();
      expect(wrapperOf(fixture, 'app-onboarding-card').hidden).toBe(false);
    });

    it('hides the onboarding card while the Vandaag strip shows', () => {
      const fixture = create({ render: true, onboarding: unfinished, today: { date: '2026-12-18', events: [], openPolls: [poll] } });
      fixture.detectChanges();
      expect(fixture.nativeElement.querySelector('.today-strip')).not.toBeNull();
      expect(wrapperOf(fixture, 'app-onboarding-card').hidden).toBe(true);
      expect(wrapperOf(fixture, 'app-year-in-review-banner').hidden).toBe(true);
    });
  });

  describe('idempotency key', () => {
    const keyOfCall = (n: number) => orderService.submit.mock.calls[n][1] as string;

    beforeEach(() => vi.spyOn(console, 'error').mockImplementation(() => {}));

    it('sends the same key again when the same order is retried after a lost answer (no queue in the app)', () => {
      embedded = true;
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

  describe('offline queue', () => {
    const offline = () => throwError(() => new HttpErrorResponse({ status: 0 }));

    beforeEach(() => vi.spyOn(console, 'error').mockImplementation(() => {}));
    afterEach(() => vi.useRealTimers());

    it('queues an order without an answer, clears the form and sends it later with the same key', async () => {
      vi.useFakeTimers();
      orderService.submit.mockReturnValueOnce(offline());
      create();
      const queue = TestBed.inject(OfflineOrderQueueService);
      component.toggleProduct('p1');
      component.toggleUser('u1');
      component.submitOrder();

      expect(queue.items()).toHaveLength(1);
      const queued = queue.items()[0];
      expect(queued.key).toBe(orderService.submit.mock.calls[0][1]);
      expect(queued.description).toBe('Biertje');
      expect(queued.people).toEqual(['Ricardo', 'Alice de Vries']);
      expect(queued.total).toBe(3);
      expect(component.selectedProducts()).toEqual([]);
      expect(component.isSubmitting()).toBe(false);
      expect(component.queuedNotice()).toBe('In de wachtrij: Biertje');
      expect(messageService.add).not.toHaveBeenCalledWith(expect.objectContaining({ severity: 'error' }));

      await vi.advanceTimersByTimeAsync(RETRY_DELAYS_MS[0]);

      expect(orderService.submit).toHaveBeenCalledTimes(2);
      expect(orderService.submit.mock.calls[1][1]).toBe(queued.key);
      expect(queue.items()).toEqual([]);
    });

    it('queues straight away while the browser is offline', () => {
      vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);
      create();
      component.toggleProduct('p1');
      component.submitOrder();

      expect(orderService.submit).not.toHaveBeenCalled();
      expect(TestBed.inject(OfflineOrderQueueService).items()).toHaveLength(1);
      vi.restoreAllMocks();
    });

    it('does not queue a refusal', () => {
      orderService.submit.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 409, error: { detail: 'Onvoldoende saldo' } })));
      create();
      component.toggleProduct('p1');
      component.submitOrder();

      expect(TestBed.inject(OfflineOrderQueueService).items()).toEqual([]);
      expect(component.selectedProducts()).toEqual(['p1']);
    });

    it('works on the last loaded data when the API is unreachable', () => {
      create();
      TestBed.resetTestingModule();
      orderService.initialize.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));

      create();

      expect(component.isLoading()).toBe(false);
      expect(component.products().map(p => p.id)).toEqual(['p1', 'p2']);
      expect(component.offlineSince()).not.toBeNull();
      expect(messageService.add).not.toHaveBeenCalledWith(expect.objectContaining({ detail: 'Laden van gegevens mislukt' }));
    });

    it('shows the queue with its count and opens the sheet', () => {
      orderService.submit.mockReturnValue(offline());
      const fixture = create({ render: true });
      component.toggleProduct('p1');
      component.submitOrder();
      fixture.detectChanges();

      const chip: HTMLButtonElement = fixture.nativeElement.querySelector('.queue-chip');
      expect(chip.textContent).toContain('1 bestelling wacht op verbinding');
      chip.click();
      expect(component.queueOpen()).toBe(true);
      expect(component.queueRows()).toHaveLength(1);
      expect(component.queueRows()[0].canRetry).toBe(false);
    });

    function queueOne(options: { failure?: string | null; ageMs?: number } = {}) {
      const queue = TestBed.inject(OfflineOrderQueueService);
      const order = {
        key: 'k-' + Math.random(),
        order: { products: ['p1'], users: ['me'], amount: 1, split: false },
        description: 'Biertje',
        people: ['Ricardo'],
        total: 1.5,
        createdAt: new Date(Date.now() - (options.ageMs ?? 0)).toISOString(),
        failure: options.failure ?? null,
      };
      queue.items.set([order]);
      return { queue, order };
    }

    it('renders a refused and a too old order with their status and a retry button', () => {
      const fixture = create({ render: true });
      const queue = TestBed.inject(OfflineOrderQueueService);
      const base = { order: { products: ['p1'], users: ['me'], amount: 1, split: false }, description: 'Biertje', people: ['Ricardo'], total: 1.5 };
      queue.items.set([
        { ...base, key: 'a', createdAt: new Date().toISOString(), failure: 'Onvoldoende saldo' },
        { ...base, key: 'b', createdAt: new Date(Date.now() - 3 * 24 * 3600_000).toISOString(), failure: null },
      ]);
      queue.waitingForSignIn.set(true);
      component.openQueue();
      fixture.detectChanges();

      const rows = component.queueRows();
      expect(rows.map(r => r.canRetry)).toEqual([true, true]);
      expect(rows[0].status).toContain('Onvoldoende saldo');
      expect(rows[1].status).toBe(TestBed.inject(LanguageService).t().pos_queue_stale);
      const text = document.body.textContent ?? '';
      expect(text).toContain('Onvoldoende saldo');
      expect(text).toContain(TestBed.inject(LanguageService).t().pos_queue_signin);
      expect(document.body.querySelectorAll('.queue-status')).toHaveLength(2);
      fixture.destroy();
    });

    it('shows since when it works on the last loaded data', () => {
      create();
      TestBed.resetTestingModule();
      orderService.initialize.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
      const fixture = create({ render: true });

      expect((fixture.nativeElement as HTMLElement).querySelector('.offline-note')).not.toBeNull();
    });

    it('reports a load failure when there is no last loaded data', () => {
      orderService.initialize.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
      create();

      expect(component.isLoading()).toBe(false);
      expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error' }));
    });

    it('loads fresh data when the browser comes back online', () => {
      create();
      TestBed.resetTestingModule();
      orderService.initialize.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
      create();
      expect(component.offlineSince()).not.toBeNull();

      orderService.initialize.mockReturnValue(of({ products, users }));
      component.onOnline();

      expect(component.offlineSince()).toBeNull();
      component.onOnline();
      expect(orderService.initialize).toHaveBeenCalledTimes(3);
    });

    it('warns when sending by hand finds no connection or needs a sign-in', async () => {
      create();
      const { queue } = queueOne();
      const flush = vi.spyOn(queue, 'flush').mockResolvedValue(0);

      await component.sendQueueNow();
      expect(messageService.add).toHaveBeenLastCalledWith(expect.objectContaining({ detail: TestBed.inject(LanguageService).t().pos_queue_still_offline }));

      queue.waitingForSignIn.set(true);
      await component.sendQueueNow();
      expect(messageService.add).toHaveBeenLastCalledWith(expect.objectContaining({ detail: TestBed.inject(LanguageService).t().pos_queue_signin }));

      messageService.add.mockClear();
      queue.waitingForSignIn.set(false);
      flush.mockResolvedValue(1);
      await component.sendQueueNow();
      expect(messageService.add).not.toHaveBeenCalled();
    });

    it.each([
      ['sent', 'success'],
      ['refused', 'error'],
      ['signin', 'warn'],
      ['retry', 'warn'],
    ] as const)('reports a retried order that was %s', async (result, severity) => {
      create();
      const { queue, order } = queueOne({ failure: 'Onvoldoende saldo' });
      vi.spyOn(queue, 'retry').mockResolvedValue(result);

      component.retryQueued(order);
      await vi.waitFor(() => expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({ severity })));
      expect(queue.retry).toHaveBeenCalledWith(order.key);
    });

    it('uses the queued failure as the message of a refused retry', async () => {
      create();
      const { queue, order } = queueOne({ failure: 'Product bestaat niet meer' });
      vi.spyOn(queue, 'retry').mockResolvedValue('refused');

      component.retryQueued(order);

      await vi.waitFor(() => expect(messageService.add).toHaveBeenCalledWith(expect.objectContaining({ detail: 'Product bestaat niet meer' })));
    });

    it('asks before sending a too old order again', async () => {
      create();
      const confirm = vi.spyOn(TestBed.inject(ConfirmationService), 'confirm');
      const { queue, order } = queueOne({ ageMs: 3 * 24 * 3600_000 });
      const retry = vi.spyOn(queue, 'retry').mockResolvedValue('sent');

      component.retryQueued(order);
      expect(retry).not.toHaveBeenCalled();
      confirm.mock.calls[0][0].accept!();

      await vi.waitFor(() => expect(retry).toHaveBeenCalledWith(order.key));
    });

    it('asks before deleting a queued order', () => {
      orderService.submit.mockReturnValue(offline());
      create();
      const confirm = vi.spyOn(TestBed.inject(ConfirmationService), 'confirm');
      component.toggleProduct('p1');
      component.submitOrder();
      const queue = TestBed.inject(OfflineOrderQueueService);

      component.deleteQueued(queue.items()[0]);
      expect(queue.items()).toHaveLength(1);
      confirm.mock.calls[0][0].accept!();

      expect(queue.items()).toEqual([]);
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

  it('keeps a minimum-saldo refusal under the order button with the way to top up', () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    orderService.submit.mockReturnValue(throwError(() => new HttpErrorResponse({
      status: 409, error: { detail: 'Onvoldoende saldo.', code: 'minimum_saldo' }
    })));
    create();
    const router = TestBed.inject(Router);
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    component.toggleProduct('p1');
    component.submitOrder();

    expect(component.minimumSaldoError()).toBe('Onvoldoende saldo.');
    expect(messageService.add).not.toHaveBeenCalledWith(expect.objectContaining({ severity: 'error' }));
    component.openTopUpInstructions();
    expect(navigate).toHaveBeenCalledWith(['/orders/saldo'], { queryParams: { opwaarderen: 1 } });

    // The selection stays after a refusal: ordering again clears the notice.
    orderService.submit.mockReturnValue(of(void 0));
    component.submitOrder();
    expect(component.minimumSaldoError()).toBeNull();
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
