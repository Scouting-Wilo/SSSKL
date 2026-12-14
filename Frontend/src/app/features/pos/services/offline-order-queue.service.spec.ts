import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { MessageService } from '@openng/optimus-ui/api';
import { Observable, TimeoutError, of, throwError } from 'rxjs';
import { vi } from 'vitest';
import {
  MAX_AUTOMATIC_AGE_MS, OfflineOrderQueueService, QueuedOrder, RETRY_DELAYS_MS, isConnectionError, isStale
} from './offline-order-queue.service';
import { OrderService } from '../../orders/services/order.service';
import { AuthService } from '../../../core/auth/auth.service';
import { EmbeddedService } from '../../../core/services/embedded.service';

describe('OfflineOrderQueueService', () => {
  let submit: ReturnType<typeof vi.fn>;
  let refreshCurrentUser: ReturnType<typeof vi.fn>;
  let messageAdd: ReturnType<typeof vi.fn>;
  let currentUser: ReturnType<typeof signal<{ id: string } | null>>;
  let authenticated: ReturnType<typeof signal<boolean>>;

  const offline = () => throwError(() => new HttpErrorResponse({ status: 0, url: '/api/v1/Order' }));
  const refused = (status: number, detail: string) =>
    throwError(() => new HttpErrorResponse({ status, url: '/api/v1/Order', error: { title: 'Conflict', detail } }));

  function order(key: string, ageMs = 0): QueuedOrder {
    return {
      key,
      order: { products: ['p1'], users: ['u1'], amount: 1, split: false },
      description: 'Bier',
      people: ['Jan'],
      total: 1.5,
      createdAt: new Date(Date.now() - ageMs).toISOString(),
    };
  }

  function create(embedded = false): OfflineOrderQueueService {
    TestBed.configureTestingModule({
      providers: [
        { provide: OrderService, useValue: { submit } },
        { provide: AuthService, useValue: { currentUser, isAuthenticated: authenticated, refreshCurrentUser } },
        { provide: MessageService, useValue: { add: messageAdd } },
        { provide: EmbeddedService, useValue: { isEmbedded: embedded } },
      ],
    });
    const service = TestBed.inject(OfflineOrderQueueService);
    TestBed.tick();
    return service;
  }

  const sentKeys = () => submit.mock.calls.map(c => c[1] as string);

  beforeEach(() => {
    localStorage.clear();
    vi.useFakeTimers();
    submit = vi.fn((): Observable<null> => of(null));
    refreshCurrentUser = vi.fn();
    messageAdd = vi.fn();
    currentUser = signal<{ id: string } | null>({ id: 'me' });
    authenticated = signal(true);
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('recognises a missing answer, not an answer', () => {
    expect(isConnectionError(new HttpErrorResponse({ status: 0 }))).toBe(true);
    expect(isConnectionError(new TimeoutError())).toBe(true);
    expect(isConnectionError(new HttpErrorResponse({ status: 503 }))).toBe(false);
    expect(isConnectionError(new HttpErrorResponse({ status: 409 }))).toBe(false);
  });

  it('keeps queued orders per user in localStorage', () => {
    submit.mockImplementation(offline);
    const service = create();

    expect(service.enqueue(order('a'))).toBe(true);

    expect(JSON.parse(localStorage.getItem('ssskl.pos.queue.me')!)[0].key).toBe('a');
    expect(service.summaryText()).toBe('1 bestelling wacht op verbinding');
  });

  it('is off in the mobile app', () => {
    const service = create(true);

    expect(service.enabled).toBe(false);
    expect(service.enqueue(order('a'))).toBe(false);
  });

  it('sends the queue in order with each order\'s own key and refreshes the saldo', async () => {
    submit.mockImplementation(offline);
    const service = create();
    service.enqueue(order('a'));
    service.enqueue(order('b'));
    submit.mockReset().mockImplementation(() => of(null));

    const sent = await service.flush();

    expect(sent).toBe(2);
    expect(sentKeys()).toEqual(['a', 'b']);
    expect(service.items()).toEqual([]);
    expect(localStorage.getItem('ssskl.pos.queue.me')).toBeNull();
    expect(refreshCurrentUser).toHaveBeenCalled();
    expect(messageAdd).toHaveBeenCalledWith(expect.objectContaining({ detail: '2 bestellingen uit de wachtrij verstuurd' }));
  });

  it('stops at an order without an answer and tries it again later with the same key', async () => {
    submit.mockImplementation(offline);
    const service = create();
    service.enqueue(order('a'));
    service.enqueue(order('b'));
    submit.mockClear();

    await service.flush();
    expect(sentKeys()).toEqual(['a']);
    expect(service.items().map(o => o.key)).toEqual(['a', 'b']);

    submit.mockImplementation(() => of(null));
    await vi.advanceTimersByTimeAsync(RETRY_DELAYS_MS[0]);

    expect(sentKeys()).toEqual(['a', 'a', 'b']);
    expect(service.items()).toEqual([]);
  });

  it('keeps retrying after a server error', async () => {
    submit.mockImplementation(offline);
    const service = create();
    service.enqueue(order('a'));
    submit.mockClear().mockImplementation(() => throwError(() => new HttpErrorResponse({ status: 503, url: '/api/v1/Order' })));

    await service.flush();
    await vi.advanceTimersByTimeAsync(RETRY_DELAYS_MS[0]);

    expect(sentKeys()).toEqual(['a', 'a']);
    expect(service.items()).toHaveLength(1);
    expect(service.failedCount()).toBe(0);
  });

  it('keeps a refused order as failed with the API\'s message and sends the rest', async () => {
    submit.mockImplementation(offline);
    const service = create();
    service.enqueue(order('a'));
    service.enqueue(order('b'));
    submit.mockClear()
      .mockImplementationOnce(() => refused(409, 'Onvoldoende saldo'))
      .mockImplementation(() => of(null));

    await service.flush();

    expect(sentKeys()).toEqual(['a', 'b']);
    expect(service.items()).toHaveLength(1);
    expect(service.items()[0].failure).toBe('Onvoldoende saldo');
    expect(service.summaryText()).toBe('1 bestelling mislukt');
    expect(service.needsAttention()).toBe(true);

    // Never sent again by itself.
    await vi.advanceTimersByTimeAsync(10 * 60_000);
    await service.flush();
    expect(sentKeys()).toHaveLength(2);
  });

  it('waits for the next sign-in after a 401', async () => {
    submit.mockImplementation(offline);
    const service = create();
    service.enqueue(order('a'));
    submit.mockClear().mockImplementation(() => throwError(() => new HttpErrorResponse({ status: 401, url: '/api/v1/Order' })));

    await service.flush();
    await vi.advanceTimersByTimeAsync(10 * 60_000);

    expect(sentKeys()).toEqual(['a']);
    expect(service.waitingForSignIn()).toBe(true);
    expect(service.items()).toHaveLength(1);

    // Signed out and in again: the queue goes.
    submit.mockImplementation(() => of(null));
    currentUser.set(null);
    authenticated.set(false);
    TestBed.tick();
    expect(service.items()).toEqual([]);
    currentUser.set({ id: 'me' });
    authenticated.set(true);
    TestBed.tick();
    await vi.advanceTimersByTimeAsync(0);

    expect(sentKeys()).toEqual(['a', 'a']);
    expect(service.items()).toEqual([]);
  });

  it('does not send orders older than 36 hours by itself, but by hand', async () => {
    submit.mockImplementation(offline);
    const service = create();
    service.enqueue(order('old', MAX_AUTOMATIC_AGE_MS + 60_000));
    service.enqueue(order('new'));
    submit.mockClear().mockImplementation(() => of(null));

    await service.flush();
    expect(sentKeys()).toEqual(['new']);
    expect(isStale(service.items()[0], Date.now())).toBe(true);

    const result = await service.retry('old');

    expect(result).toBe('sent');
    expect(sentKeys()).toEqual(['new', 'old']);
    expect(service.items()).toEqual([]);
  });

  it('loads the signed-in user\'s queue and sends it', async () => {
    localStorage.setItem('ssskl.pos.queue.me', JSON.stringify([order('stored')]));
    localStorage.setItem('ssskl.pos.queue.someone', JSON.stringify([order('theirs')]));

    create();
    await vi.advanceTimersByTimeAsync(0);

    expect(sentKeys()).toEqual(['stored']);
    expect(localStorage.getItem('ssskl.pos.queue.someone')).not.toBeNull();
  });

  it('removes an order without sending it', () => {
    submit.mockImplementation(offline);
    const service = create();
    service.enqueue(order('a'));
    service.enqueue(order('b'));

    service.remove('a');

    expect(service.items().map(o => o.key)).toEqual(['b']);
    expect(JSON.parse(localStorage.getItem('ssskl.pos.queue.me')!).map((o: QueuedOrder) => o.key)).toEqual(['b']);
  });

  it('keeps the POS data per user and forgets it on sign-out', () => {
    const service = create();
    service.saveSnapshot({ products: [], users: [{ id: 'me' } as never] });

    expect(service.loadSnapshot()?.data.users?.length).toBe(1);

    // Reloaded offline: the API can't say who is signed in, the session is still there.
    currentUser.set(null);
    TestBed.tick();
    expect(service.loadSnapshot()).not.toBeNull();

    authenticated.set(false);
    TestBed.tick();
    expect(localStorage.getItem('ssskl.pos.snapshot.me')).toBeNull();
  });
  it('sends again when the browser comes back online or the page becomes visible', async () => {
    submit.mockImplementation(offline);
    const service = create();
    service.enqueue(order('a'));
    submit.mockClear().mockImplementation(() => of(null));

    window.dispatchEvent(new Event('online'));
    await vi.advanceTimersByTimeAsync(0);
    expect(sentKeys()).toEqual(['a']);

    submit.mockImplementation(offline);
    service.enqueue(order('b'));
    submit.mockClear().mockImplementation(() => of(null));
    document.dispatchEvent(new Event('visibilitychange'));
    await vi.advanceTimersByTimeAsync(0);
    expect(sentKeys()).toEqual(['b']);
  });

  it('reports the outcome of a retry by hand', async () => {
    submit.mockImplementation(offline);
    const service = create();
    service.enqueue(order('a'));

    submit.mockImplementation(() => throwError(() => new HttpErrorResponse({ status: 401, url: '/api/v1/Order' })));
    expect(await service.retry('a')).toBe('signin');
    expect(service.waitingForSignIn()).toBe(true);

    submit.mockImplementation(offline);
    expect(await service.retry('a')).toBe('retry');
    expect(await service.retry('unknown')).toBeNull();

    submit.mockImplementation(() => throwError(() => new HttpErrorResponse({ status: 400, url: '/api/v1/Order', error: { title: 'Ongeldig' } })));
    expect(await service.retry('a')).toBe('refused');
    expect(service.items()[0].failure).toBe('Ongeldig');

    submit.mockImplementation(() => throwError(() => new HttpErrorResponse({ status: 422, url: '/api/v1/Order', error: {} })));
    expect(await service.retry('a')).toBe('refused');
    expect(service.items()[0].failure).toBe('Bestelling mislukt');
  });

  it('sends again after a pass that was busy and counts what was sent', async () => {
    submit.mockImplementation(offline);
    const service = create();
    service.enqueue(order('a'));
    service.enqueue(order('b'));
    submit.mockClear().mockImplementation(() => of(null));

    const first = service.flush(true);
    const second = service.flush(true);

    expect(await second).toBe(0);
    expect(await first).toBe(2);
    expect(service.summaryText()).toBe('');
    expect(service.sentText(2)).toContain('2');
  });

  it('describes waiting and refused orders', async () => {
    submit.mockImplementation(offline);
    const service = create();
    service.enqueue(order('a'));
    service.enqueue(order('b'));
    service.enqueue(order('c'));
    expect(service.summaryText()).toContain('3');

    submit.mockImplementation(() => refused(409, 'Onvoldoende saldo'));
    await service.retry('a');
    await service.retry('b');
    expect(service.failedCount()).toBe(2);
    expect(service.summaryText()).toContain('·');
  });

  it('ignores broken stored data', () => {
    localStorage.setItem('ssskl.pos.queue.me', '{not json');
    localStorage.setItem('ssskl.pos.snapshot.me', '{not json');
    const service = create();

    expect(service.items()).toEqual([]);
    expect(service.loadSnapshot()).toBeNull();
  });

  it('keeps nothing without a user', () => {
    currentUser.set(null);
    authenticated.set(false);
    const service = create();

    expect(service.enqueue(order('a'))).toBe(false);
    expect(service.loadSnapshot()).toBeNull();
  });
});
