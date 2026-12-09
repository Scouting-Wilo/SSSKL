/**
 * A random id for an Idempotency-Key header. crypto.randomUUID only exists in secure contexts, so plain-HTTP
 * dev servers (e.g. `npm run start:mobile` on the LAN) fall back to crypto.getRandomValues, which works everywhere.
 */
export function newRequestId(): string {
  if (typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID();
  }
  const bytes = crypto.getRandomValues(new Uint8Array(16));
  return Array.from(bytes, b => b.toString(16).padStart(2, '0')).join('');
}
