import { HttpErrorResponse } from '@angular/common/http';

export function formatEuro(amount: number): string {
  return new Intl.NumberFormat('nl-NL', { style: 'currency', currency: 'EUR' }).format(amount);
}

/** The API's Dutch explanation of a 400/409, or the fallback. */
export function problemText(err: HttpErrorResponse, fallback: string): string {
  return (err.status === 400 || err.status === 409) && typeof err.error?.detail === 'string' ? err.error.detail : fallback;
}
