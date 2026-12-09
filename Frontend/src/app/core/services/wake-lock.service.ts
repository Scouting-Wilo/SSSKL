import { DOCUMENT, Injectable, inject } from '@angular/core';

/**
 * Keeps the screen on (Screen Wake Lock API) while at least one caller holds it: the kiosk POS and the
 * live display. The browser drops the lock when the page is hidden, so it is asked again when the page
 * shows. Does nothing where the browser has no wake lock or refuses it (battery saver, no HTTPS).
 */
@Injectable({ providedIn: 'root' })
export class WakeLockService {
  private readonly document = inject(DOCUMENT);
  private sentinel: WakeLockSentinel | null = null;
  private holders = 0;

  private readonly onVisibilityChange = () => {
    if (this.document.visibilityState === 'visible' && this.holders > 0) {
      void this.request();
    }
  };

  /** Keeps the screen on until the returned function is called (calling it again does nothing). */
  acquire(): () => void {
    this.holders++;
    if (this.holders === 1) {
      this.document.addEventListener('visibilitychange', this.onVisibilityChange);
      void this.request();
    }
    let released = false;
    return () => {
      if (released) {
        return;
      }
      released = true;
      this.holders--;
      if (this.holders === 0) {
        this.document.removeEventListener('visibilitychange', this.onVisibilityChange);
        const sentinel = this.sentinel;
        this.sentinel = null;
        sentinel?.release().catch(() => undefined);
      }
    };
  }

  private async request(): Promise<void> {
    const wakeLock = this.document.defaultView?.navigator?.wakeLock;
    if (!wakeLock || (this.sentinel && !this.sentinel.released)) {
      return;
    }
    try {
      const sentinel = await wakeLock.request('screen');
      if (this.holders === 0) {
        await sentinel.release();
        return;
      }
      this.sentinel = sentinel;
    } catch {
      // Refused (battery saver, hidden page): the screen just turns off as usual.
    }
  }
}
