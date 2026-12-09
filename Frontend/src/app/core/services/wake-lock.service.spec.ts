import { TestBed } from '@angular/core/testing';
import { DOCUMENT } from '@angular/core';
import { vi } from 'vitest';
import { WakeLockService } from './wake-lock.service';

describe('WakeLockService', () => {
  let request: ReturnType<typeof vi.fn>;
  let sentinel: { released: boolean; release: ReturnType<typeof vi.fn> };
  let visibility: DocumentVisibilityState;
  const listeners: Record<string, () => void> = {};

  function create(withWakeLock = true) {
    sentinel = { released: false, release: vi.fn(() => { sentinel.released = true; return Promise.resolve(); }) };
    request = vi.fn(() => Promise.resolve(sentinel));
    visibility = 'visible';
    const doc = {
      get visibilityState() { return visibility; },
      defaultView: { navigator: withWakeLock ? { wakeLock: { request } } : {} },
      addEventListener: vi.fn((type: string, fn: () => void) => { listeners[type] = fn; }),
      removeEventListener: vi.fn((type: string) => { delete listeners[type]; }),
    };
    TestBed.configureTestingModule({ providers: [{ provide: DOCUMENT, useValue: doc }] });
    return TestBed.inject(WakeLockService);
  }

  it('asks for a screen wake lock once and releases it with the last holder', async () => {
    const service = create();

    const first = service.acquire();
    const second = service.acquire();
    await Promise.resolve();
    expect(request).toHaveBeenCalledTimes(1);
    expect(request).toHaveBeenCalledWith('screen');

    first();
    first();
    expect(sentinel.release).not.toHaveBeenCalled();
    second();
    expect(sentinel.release).toHaveBeenCalledTimes(1);
    expect(listeners['visibilitychange']).toBeUndefined();
  });

  it('asks again when the page shows after the browser dropped the lock', async () => {
    const service = create();
    service.acquire();
    await Promise.resolve();
    sentinel.released = true;

    listeners['visibilitychange']();

    expect(request).toHaveBeenCalledTimes(2);
  });

  it('does nothing where the browser has no wake lock', () => {
    const service = create(false);
    expect(() => service.acquire()()).not.toThrow();
  });
});
