import { vi } from 'vitest';
import { newRequestId } from './request-id';

describe('newRequestId', () => {
  afterEach(() => vi.restoreAllMocks());

  it('returns a different id each time', () => {
    expect(newRequestId()).not.toBe(newRequestId());
  });

  it('falls back to random bytes outside a secure context', () => {
    Object.defineProperty(crypto, 'randomUUID', { value: undefined, configurable: true });
    try {
      expect(newRequestId()).toMatch(/^[0-9a-f]{32}$/);
    } finally {
      delete (crypto as { randomUUID?: unknown }).randomUUID;
    }
  });
});
