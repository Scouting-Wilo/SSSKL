import { FormControl } from '@angular/forms';
import { formatPhoneNumber, normalizePhoneNumber, phoneNumberValidator } from './phone-number';

describe('phone-number', () => {
  it.each([
    ['06 12345678', '+31612345678'],
    ['06-1234 5678', '+31612345678'],
    ['+31 (0)6 12345678', '+31612345678'],
    ['0031612345678', '+31612345678'],
    ['010 123 4567', '+31101234567'],
    ['+32 470 12 34 56', '+32470123456'],
  ])('normalizes %s to %s', (input, expected) => {
    expect(normalizePhoneNumber(input)).toBe(expected);
  });

  it.each(['123', '612345678', '06 1234567', '+0612345678', 'bel me'])('refuses %s', input => {
    expect(normalizePhoneNumber(input)).toBeNull();
  });

  it('treats empty as no number', () => {
    expect(normalizePhoneNumber('  ')).toBe('');
    expect(phoneNumberValidator(new FormControl(''))).toBeNull();
    expect(phoneNumberValidator(new FormControl('123'))).toEqual({ phoneNumber: true });
  });

  it('formats Dutch mobile numbers for reading', () => {
    expect(formatPhoneNumber('+31612345678')).toBe('+31 6 12345678');
    expect(formatPhoneNumber('+32470123456')).toBe('+32470123456');
    expect(formatPhoneNumber(null)).toBe('');
  });
});
