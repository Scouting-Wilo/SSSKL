import { ErrorHandler } from '@angular/core';

/** Messages browsers use when a lazy-loaded chunk can no longer be fetched (Chrome, Safari, Firefox, webpack). */
const CHUNK_LOAD_ERROR = /Failed to fetch dynamically imported module|Importing a module script failed|error loading dynamically imported module|ChunkLoadError/i;

/** Session storage key holding when the page last reloaded for a failed chunk. */
export const CHUNK_RELOAD_KEY = 'ssskl-chunk-reload-at';

/** Don't reload again within this window, so a chunk that's really missing doesn't loop and still gets reported. */
const RELOAD_COOLDOWN_MS = 60_000;

/** Whether the error (or a promise rejection wrapping it) is a failed fetch of a lazy-loaded chunk. */
export function isChunkLoadError(error: unknown): boolean {
  const candidates = [error, (error as { rejection?: unknown } | null)?.rejection];
  return candidates.some(candidate => {
    const message = candidate instanceof Error
      ? `${candidate.name}: ${candidate.message}`
      : typeof candidate === 'string' ? candidate : '';
    return CHUNK_LOAD_ERROR.test(message);
  });
}

/**
 * After a deploy, a tab that still runs the previous build asks for chunk files that no longer exist.
 * Reloading picks up the new build, so this handler reloads once instead of reporting the error; any
 * other error, or a chunk error right after such a reload, goes to the wrapped handler (Sentry).
 */
export class ChunkReloadErrorHandler implements ErrorHandler {
  constructor(
    private readonly inner: ErrorHandler,
    private readonly windowRef: Window | null,
    private readonly now: () => number = Date.now
  ) {}

  handleError(error: unknown): void {
    if (isChunkLoadError(error) && this.reloadOnce()) {
      return;
    }
    this.inner.handleError(error);
  }

  private reloadOnce(): boolean {
    if (!this.windowRef) {
      return false;
    }
    try {
      const storage = this.windowRef.sessionStorage;
      const last = Number(storage.getItem(CHUNK_RELOAD_KEY) ?? 0);
      if (this.now() - last < RELOAD_COOLDOWN_MS) {
        return false;
      }
      storage.setItem(CHUNK_RELOAD_KEY, String(this.now()));
    } catch {
      // No session storage (privacy mode): without the guard a reload could loop, so report instead.
      return false;
    }
    this.windowRef.location.reload();
    return true;
  }
}
