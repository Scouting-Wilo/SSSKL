import { DOCUMENT, DestroyRef, Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { MessageService } from '@openng/optimus-ui/api';
import { TimeoutError, firstValueFrom, timeout } from 'rxjs';
import { OrderService } from '../../orders/services/order.service';
import { AuthService } from '../../../core/auth/auth.service';
import { EmbeddedService } from '../../../core/services/embedded.service';
import { LanguageService } from '../../../core/services/language.service';
import { OrderInitializeDto, OrderSubmitDto } from '../../../core/models/order.model';

/**
 * The API keeps an Idempotency-Key for 2 days. Older orders aren't sent automatically (a resend after the key expired
 * could charge twice); they are shown as "te oud" for someone to check.
 */
export const MAX_AUTOMATIC_AGE_MS = 36 * 60 * 60 * 1000;
/** Waits between automatic attempts while the connection stays down; the last one repeats. */
export const RETRY_DELAYS_MS = [15_000, 30_000, 60_000, 120_000, 300_000];
/** An order without an answer after this long counts as "no connection" (and goes to, or stays in, the queue). */
export const SEND_TIMEOUT_MS = 20_000;

const QUEUE_PREFIX = 'ssskl.pos.queue.';
const SNAPSHOT_PREFIX = 'ssskl.pos.snapshot.';
/** The last signed-in user, for a page that is reloaded offline (the API can't say who is signed in then). */
const LAST_USER_KEY = 'ssskl.pos.lastUser';

/** An order the POS couldn't send for lack of a connection, kept in localStorage until it is sent. */
export interface QueuedOrder {
  /** The Idempotency-Key of every attempt, so the API charges it once. */
  key: string;
  order: OrderSubmitDto;
  /** What was ordered, e.g. "2× Bier, Fris". */
  description: string;
  /** The names of the people it was ordered for. */
  people: string[];
  /** The price the POS showed; the API computes the real one when the order arrives. */
  total: number;
  /** ISO date. */
  createdAt: string;
  /** The API refused it (a 4xx): its message. Not sent again automatically. */
  failure?: string | null;
}

/** The POS data as last loaded. */
export interface PosSnapshot {
  data: OrderInitializeDto;
  /** ISO date. */
  savedAt: string;
}

export type QueueResult = 'sent' | 'refused' | 'retry' | 'signin';

/** True for a failure where the order may never have reached the API: no connection, or no answer in time. */
export function isConnectionError(err: unknown): boolean {
  return err instanceof TimeoutError || (err instanceof HttpErrorResponse && err.status === 0);
}

export function isFailed(order: QueuedOrder): boolean {
  return order.failure != null;
}

export function isStale(order: QueuedOrder, now: number): boolean {
  return !isFailed(order) && now - Date.parse(order.createdAt) > MAX_AUTOMATIC_AGE_MS;
}

/** Waiting to be sent automatically: not refused and not too old. */
export function isPending(order: QueuedOrder, now: number): boolean {
  return !isFailed(order) && !isStale(order, now);
}

/**
 * The POS's queue of orders that couldn't be sent for lack of a connection, per signed-in user in localStorage. Sends
 * them in order, each with its own Idempotency-Key every time (so the API never charges one twice): when the browser
 * comes back online, when the page becomes visible again, at start-up and on a timer that waits longer after every
 * failed attempt. A definitive answer ends the retries: placed → removed (and the saldo refreshed); refused (4xx) →
 * kept as failed with the API's message; 401 → kept until the next sign-in; no answer or 5xx → tried again later.
 * Also keeps the last loaded POS data, so the POS works offline. Off in the mobile app (embedded mode), which hands
 * the POS to its own native Kassa with its own queue.
 */
@Injectable({ providedIn: 'root' })
export class OfflineOrderQueueService {
  private readonly orderService = inject(OrderService);
  private readonly authService = inject(AuthService);
  private readonly messageService = inject(MessageService);
  private readonly ls = inject(LanguageService);
  private readonly document = inject(DOCUMENT);

  /** Not in the mobile app: its native Kassa queues orders itself, so nothing is queued twice. */
  readonly enabled = !inject(EmbeddedService).isEmbedded;

  /** The current user's queued orders, oldest first. */
  readonly items = signal<QueuedOrder[]>([]);
  readonly isSending = signal(false);
  /** The API answered 401: nothing is sent until the user signs in again. */
  readonly waitingForSignIn = signal(false);
  /** The time the stale checks use; updated with every change. */
  readonly now = signal(Date.now());

  readonly pendingCount = computed(() => this.items().filter(o => isPending(o, this.now())).length);
  readonly failedCount = computed(() => this.items().filter(isFailed).length);
  /** Refused or too old: someone has to look at them. */
  readonly needsAttention = computed(() => this.items().some(o => !isPending(o, this.now())));

  private readonly lastUserId = signal<string | null>(this.read(LAST_USER_KEY));
  /** Whose queue is loaded: the signed-in user, or (offline, with a session) the last one. */
  readonly userId = computed(() => {
    const id = this.authService.currentUser()?.id;
    if (id) {
      return id;
    }
    return this.authService.isAuthenticated() ? this.lastUserId() : null;
  });

  private generation = 0;
  private attempt = 0;
  private sending = false;
  private sendAgain = false;
  private retryTimer: ReturnType<typeof setTimeout> | undefined;

  constructor() {
    const win = this.document.defaultView;
    if (!this.enabled) {
      return;
    }

    // Load the signed-in user's queue and send what waited.
    let previousUser: string | null = null;
    effect(() => {
      const user = this.userId();
      untracked(() => {
        if (user === previousUser) {
          return;
        }
        if (user) {
          this.write(LAST_USER_KEY, user);
          this.lastUserId.set(user);
        } else if (previousUser) {
          // Signed out: the POS data (everyone's names) goes; the queue stays for that user's next sign-in.
          this.removeStored(SNAPSHOT_PREFIX + previousUser);
          this.removeStored(LAST_USER_KEY);
          this.lastUserId.set(null);
        }
        previousUser = user;
        this.load(user);
      });
    });

    if (win) {
      const onOnline = () => {
        this.attempt = 0;
        void this.flush();
      };
      const onVisible = () => {
        if (this.document.visibilityState === 'visible') {
          void this.flush();
        }
      };
      win.addEventListener('online', onOnline);
      this.document.addEventListener('visibilitychange', onVisible);
      inject(DestroyRef).onDestroy(() => {
        win.removeEventListener('online', onOnline);
        this.document.removeEventListener('visibilitychange', onVisible);
        clearTimeout(this.retryTimer);
      });
    }
  }

  /** Adds an order that couldn't be sent. False when it can't be kept (no user, or the queue is off). */
  enqueue(order: QueuedOrder): boolean {
    const user = this.userId();
    if (!this.enabled || !user) {
      return false;
    }
    this.setItems(user, [...this.items(), order]);
    this.scheduleRetry();
    return true;
  }

  /**
   * Sends the waiting orders in order; resolves with how many were placed. Stops at the first one without an answer
   * (and tries again later) or a 401. Automatic attempts skip while the browser is offline or the session is gone;
   * `manual` (someone pressed "Nu versturen") tries anyway.
   */
  async flush(manual = false): Promise<number> {
    if (!this.enabled) {
      return 0;
    }
    if (this.sending) {
      this.sendAgain = true;
      return 0;
    }
    this.sending = true;
    clearTimeout(this.retryTimer);
    if (manual) {
      this.attempt = 0;
      this.waitingForSignIn.set(false);
    }
    let sent = 0;
    try {
      do {
        this.sendAgain = false;
        sent += await this.pass(manual);
      } while (this.sendAgain);
    } finally {
      this.sending = false;
      this.isSending.set(false);
    }
    if (sent > 0) {
      this.authService.refreshCurrentUser();
      this.messageService.add({ severity: 'success', summary: this.ls.t().success, detail: this.sentText(sent) });
    }
    return sent;
  }

  /**
   * Sends one order now, by hand: a refused one again, or one too old to go automatically (whoever retries checked it
   * wasn't booked yet). Same key as before.
   */
  async retry(key: string): Promise<QueueResult | null> {
    const order = this.items().find(o => o.key === key);
    if (!this.enabled || !order || this.sending) {
      return null;
    }
    this.sending = true;
    this.isSending.set(true);
    this.waitingForSignIn.set(false);
    let result: QueueResult;
    try {
      result = await this.send({ ...order, failure: null }, this.generation);
    } finally {
      this.sending = false;
      this.isSending.set(false);
    }
    if (result === 'sent') {
      this.authService.refreshCurrentUser();
    } else if (result === 'signin') {
      this.waitingForSignIn.set(true);
    } else if (result === 'retry') {
      this.scheduleRetry();
    }
    return result;
  }

  /** Removes an order without sending it (after the user confirmed). */
  remove(key: string): void {
    const user = this.userId();
    if (user) {
      this.setItems(user, this.items().filter(o => o.key !== key));
    }
  }

  /** Keeps the POS data for offline use. */
  saveSnapshot(data: OrderInitializeDto): void {
    const user = this.userId();
    if (this.enabled && user) {
      this.write(SNAPSHOT_PREFIX + user, JSON.stringify({ data, savedAt: new Date().toISOString() } satisfies PosSnapshot));
    }
  }

  /** The POS data as last loaded by the current user, or null. */
  loadSnapshot(): PosSnapshot | null {
    const user = this.userId();
    if (!this.enabled || !user) {
      return null;
    }
    try {
      const raw = this.read(SNAPSHOT_PREFIX + user);
      return raw ? JSON.parse(raw) as PosSnapshot : null;
    } catch {
      return null;
    }
  }

  /** "3 bestellingen wachten op verbinding" / "1 bestelling mislukt" (both when there are both). */
  readonly summaryText = computed(() => {
    const failed = this.failedCount();
    const waiting = this.items().length - failed;
    const parts: string[] = [];
    if (waiting > 0) {
      parts.push(waiting === 1 ? this.ls.t().pos_queue_waiting_one : this.ls.translate('pos_queue_waiting', { count: waiting }));
    }
    if (failed > 0) {
      parts.push(failed === 1 ? this.ls.t().pos_queue_failed_one : this.ls.translate('pos_queue_failed', { count: failed }));
    }
    return parts.join(' · ');
  });

  sentText(count: number): string {
    return count === 1 ? this.ls.t().pos_queue_sent_one : this.ls.translate('pos_queue_sent', { count });
  }

  private load(user: string | null) {
    this.generation++;
    this.attempt = 0;
    this.waitingForSignIn.set(false);
    clearTimeout(this.retryTimer);
    let items: QueuedOrder[] = [];
    if (user) {
      try {
        const parsed = JSON.parse(this.read(QUEUE_PREFIX + user) ?? '[]');
        items = Array.isArray(parsed) ? parsed : [];
      } catch {
        items = [];
      }
    }
    this.items.set(items);
    this.now.set(Date.now());
    if (items.length) {
      void this.flush();
    }
  }

  private async pass(manual: boolean): Promise<number> {
    const generation = this.generation;
    const offline = this.document.defaultView?.navigator?.onLine === false;
    if (!manual && (this.waitingForSignIn() || offline)) {
      // The online event (or the timer, in case it doesn't come) starts the next pass.
      this.scheduleRetry();
      return 0;
    }
    let sent = 0;
    const tried = new Set<string>();
    for (;;) {
      if (generation !== this.generation) {
        return sent;
      }
      const now = Date.now();
      const next = this.items().find(o => isPending(o, now) && !tried.has(o.key));
      if (!next) {
        return sent;
      }
      tried.add(next.key);
      this.isSending.set(true);
      switch (await this.send(next, generation)) {
        case 'sent':
          sent++;
          this.attempt = 0;
          break;
        case 'refused':
          // The next one may still go through: a refusal is about this order only.
          break;
        case 'signin':
          this.waitingForSignIn.set(true);
          return sent;
        default:
          // Keep it: the ones behind it wait for it.
          this.attempt++;
          this.scheduleRetry();
          return sent;
      }
    }
  }

  /** Sends one order and updates the queue with the answer. */
  private async send(order: QueuedOrder, generation: number): Promise<QueueResult> {
    try {
      await firstValueFrom(this.orderService.submit(order.order, order.key).pipe(timeout(SEND_TIMEOUT_MS)), { defaultValue: null });
      this.replace(order.key, null, generation);
      return 'sent';
    } catch (err) {
      if (isConnectionError(err)) {
        return 'retry';
      }
      if (!(err instanceof HttpErrorResponse) || err.status === 401 || err.url?.includes('/identity/')) {
        // The session is gone (a 401, or the token refresh failed): wait for the next sign-in.
        return 'signin';
      }
      if (err.status >= 400 && err.status < 500 && err.status !== 408 && err.status !== 429) {
        const detail = typeof err.error?.detail === 'string' && err.error.detail
          ? err.error.detail
          : typeof err.error?.title === 'string' && err.error.title ? err.error.title : this.ls.t().order_failed;
        this.replace(order.key, { ...order, failure: detail }, generation);
        return 'refused';
      }
      return 'retry';
    }
  }

  private replace(key: string, replacement: QueuedOrder | null, generation: number) {
    const user = this.userId();
    if (generation !== this.generation || !user) {
      return;
    }
    const items = replacement
      ? this.items().map(o => o.key === key ? replacement : o)
      : this.items().filter(o => o.key !== key);
    this.setItems(user, items);
  }

  private setItems(user: string, items: QueuedOrder[]) {
    this.items.set(items);
    this.now.set(Date.now());
    if (items.length) {
      this.write(QUEUE_PREFIX + user, JSON.stringify(items));
    } else {
      this.removeStored(QUEUE_PREFIX + user);
    }
  }

  /** Plans the next automatic pass, when there is something to send. */
  private scheduleRetry() {
    clearTimeout(this.retryTimer);
    const now = Date.now();
    if (this.waitingForSignIn() || !this.items().some(o => isPending(o, now))) {
      return;
    }
    const delay = RETRY_DELAYS_MS[Math.min(Math.max(0, this.attempt - 1), RETRY_DELAYS_MS.length - 1)];
    this.retryTimer = setTimeout(() => void this.flush(), delay);
  }

  private get storage(): Storage | null {
    try {
      return this.document.defaultView?.localStorage ?? null;
    } catch {
      return null; // storage blocked
    }
  }

  private read(key: string): string | null {
    try {
      return this.storage?.getItem(key) ?? null;
    } catch {
      return null;
    }
  }

  private write(key: string, value: string) {
    try {
      this.storage?.setItem(key, value);
    } catch (err) {
      // Full or blocked: the queue stays in memory and is written again with the next change.
      console.error(err);
    }
  }

  private removeStored(key: string) {
    try {
      this.storage?.removeItem(key);
    } catch {
      // ignore
    }
  }
}
