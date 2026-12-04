import { ErrorHandler } from '@angular/core';
import { vi } from 'vitest';
import { CHUNK_RELOAD_KEY, ChunkReloadErrorHandler, isChunkLoadError } from './chunk-reload-error-handler';

describe('isChunkLoadError', () => {
  it.each([
    new TypeError('Failed to fetch dynamically imported module: https://example.test/chunk-ABC.js'),
    new TypeError('Importing a module script failed.'),
    new TypeError('error loading dynamically imported module: https://example.test/chunk-ABC.js'),
    'ChunkLoadError: Loading chunk 12 failed.',
    { rejection: new TypeError('Failed to fetch dynamically imported module: x') }
  ])('detects %s', error => {
    expect(isChunkLoadError(error)).toBe(true);
  });

  it.each([new Error('Something else'), null, undefined, 42, { rejection: 'nope' }])('ignores %s', error => {
    expect(isChunkLoadError(error)).toBe(false);
  });
});

describe('ChunkReloadErrorHandler', () => {
  const chunkError = new TypeError('Failed to fetch dynamically imported module: https://example.test/chunk-ABC.js');

  function setup(now = 1_000_000, storage: Storage = createStorage()) {
    const inner = { handleError: vi.fn() } as unknown as ErrorHandler & { handleError: ReturnType<typeof vi.fn> };
    const reload = vi.fn();
    const windowRef = { sessionStorage: storage, location: { reload } } as unknown as Window;
    const handler = new ChunkReloadErrorHandler(inner, windowRef, () => now);
    return { handler, inner, reload, storage };
  }

  function createStorage(): Storage {
    const values = new Map<string, string>();
    return {
      getItem: (key: string) => values.get(key) ?? null,
      setItem: (key: string, value: string) => void values.set(key, value)
    } as Storage;
  }

  it('reloads instead of reporting a chunk load error', () => {
    const { handler, inner, reload, storage } = setup();

    handler.handleError(chunkError);

    expect(reload).toHaveBeenCalledOnce();
    expect(inner.handleError).not.toHaveBeenCalled();
    expect(storage.getItem(CHUNK_RELOAD_KEY)).toBe('1000000');
  });

  it('reports a chunk load error that happens again right after a reload', () => {
    const storage = createStorage();
    storage.setItem(CHUNK_RELOAD_KEY, String(1_000_000 - 5_000));
    const { handler, inner, reload } = setup(1_000_000, storage);

    handler.handleError(chunkError);

    expect(reload).not.toHaveBeenCalled();
    expect(inner.handleError).toHaveBeenCalledWith(chunkError);
  });

  it('reloads again once the cooldown has passed', () => {
    const storage = createStorage();
    storage.setItem(CHUNK_RELOAD_KEY, String(1_000_000 - 120_000));
    const { handler, reload } = setup(1_000_000, storage);

    handler.handleError(chunkError);

    expect(reload).toHaveBeenCalledOnce();
  });

  it('reports instead of reloading when session storage is unavailable', () => {
    const storage = { getItem: () => { throw new Error('denied'); } } as unknown as Storage;
    const { handler, inner, reload } = setup(1_000_000, storage);

    handler.handleError(chunkError);

    expect(reload).not.toHaveBeenCalled();
    expect(inner.handleError).toHaveBeenCalledWith(chunkError);
  });

  it('reports when there is no window', () => {
    const inner = { handleError: vi.fn() };
    const handler = new ChunkReloadErrorHandler(inner as unknown as ErrorHandler, null);

    handler.handleError(chunkError);

    expect(inner.handleError).toHaveBeenCalledWith(chunkError);
  });

  it('passes other errors to the wrapped handler', () => {
    const { handler, inner, reload } = setup();
    const error = new Error('boom');

    handler.handleError(error);

    expect(inner.handleError).toHaveBeenCalledWith(error);
    expect(reload).not.toHaveBeenCalled();
  });
});
