import { LOCALE_ID, Pipe, PipeTransform, inject } from '@angular/core';
import { formatDate } from '@angular/common';

export type FriendlyDateMode = 'day' | 'dateTime';

function startOfDay(date: Date): number {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate()).getTime();
}

/**
 * One Dutch date style for the whole site: "Vandaag", "Gisteren", "Morgen", otherwise the weekday and date
 * ("za 12 dec"), with the year only when it isn't this year. `dateTime` adds the time ("Vandaag, 20:15").
 */
export function friendlyDate(
  value: string | number | Date | null | undefined,
  mode: FriendlyDateMode = 'dateTime',
  locale = 'nl-NL',
  now: Date = new Date(),
): string {
  if (value === null || value === undefined || value === '') {
    return '';
  }
  const date = value instanceof Date ? value : new Date(value);
  if (Number.isNaN(date.getTime())) {
    return '';
  }
  const days = Math.round((startOfDay(date) - startOfDay(now)) / 86_400_000);
  let day: string;
  if (days === 0) {
    day = 'Vandaag';
  } else if (days === -1) {
    day = 'Gisteren';
  } else if (days === 1) {
    day = 'Morgen';
  } else {
    const format = date.getFullYear() === now.getFullYear() ? 'EEE d MMM' : 'EEE d MMM y';
    // "za 12 dec." in nl: drop the abbreviation dots, they read as noise in lists
    day = formatDate(date, format, locale).replaceAll('.', '');
  }
  return mode === 'day' ? day : `${day}, ${formatDate(date, 'HH:mm', locale)}`;
}

@Pipe({ name: 'friendlyDate' })
export class FriendlyDatePipe implements PipeTransform {
  private readonly locale = inject(LOCALE_ID);

  transform(value: string | number | Date | null | undefined, mode: FriendlyDateMode = 'dateTime'): string {
    return friendlyDate(value, mode, this.locale);
  }
}
