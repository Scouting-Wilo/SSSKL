import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

const DUTCH_COUNTRY_CODE = '31';

/**
 * The number as the API stores it (+31612345678), '' for an empty value, or null when it isn't a phone number.
 * Mirrors the API's PhoneNumbers.Normalize: spaces, dashes, dots, slashes and brackets are ignored, 00 counts as +,
 * a single leading 0 as a Dutch number.
 */
export function normalizePhoneNumber(value: string | null | undefined): string | null {
  if (!value?.trim()) return '';
  let compact = value.replace(/[\s\-./()]/g, '');
  if (compact.startsWith('+310')) compact = '+31' + compact.slice(4);

  let digits: string;
  if (compact.startsWith('+')) digits = compact.slice(1);
  else if (compact.startsWith('00')) digits = compact.slice(2);
  else if (compact.startsWith('0')) digits = DUTCH_COUNTRY_CODE + compact.slice(1);
  else return null;

  if (!/^[1-9]\d{7,14}$/.test(digits)) return null;
  if (digits.startsWith(DUTCH_COUNTRY_CODE) && digits.length !== DUTCH_COUNTRY_CODE.length + 9) return null;
  return '+' + digits;
}

/** Form validator: empty is fine (use Validators.required for that), anything else must be a phone number. */
export const phoneNumberValidator: ValidatorFn = (control: AbstractControl<string | null>): ValidationErrors | null =>
  normalizePhoneNumber(control.value) === null ? { phoneNumber: true } : null;

/** "+31612345678" as "+31 6 12345678" for reading; other numbers stay as stored. */
export function formatPhoneNumber(value: string | null | undefined): string {
  if (!value) return '';
  const dutchMobile = /^\+316(\d{8})$/.exec(value);
  if (dutchMobile) return `+31 6 ${dutchMobile[1]}`;
  return value;
}
