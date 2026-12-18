import { registerLocaleData } from '@angular/common';
import localeNl from '@angular/common/locales/nl';
import { friendlyDate } from './friendly-date.pipe';

registerLocaleData(localeNl, 'nl-NL');

describe('friendlyDate', () => {
  const now = new Date(2026, 11, 18, 13, 0);

  it('names today, yesterday and tomorrow', () => {
    expect(friendlyDate(new Date(2026, 11, 18, 9, 5), 'dateTime', 'nl-NL', now)).toBe('Vandaag, 09:05');
    expect(friendlyDate(new Date(2026, 11, 17, 23, 59), 'day', 'nl-NL', now)).toBe('Gisteren');
    expect(friendlyDate(new Date(2026, 11, 19, 0, 1), 'day', 'nl-NL', now)).toBe('Morgen');
  });

  it('shows the weekday and date, with the year only for other years', () => {
    expect(friendlyDate(new Date(2026, 11, 12, 20, 15), 'dateTime', 'nl-NL', now)).toBe('za 12 dec, 20:15');
    expect(friendlyDate(new Date(2027, 0, 9, 10, 0), 'day', 'nl-NL', now)).toBe('za 9 jan 2027');
  });

  it('returns nothing for missing or invalid values', () => {
    expect(friendlyDate(null)).toBe('');
    expect(friendlyDate('')).toBe('');
    expect(friendlyDate('geen datum')).toBe('');
  });
});
