/** "Herhalen" on a new event: the API makes the same event on every date as separate events (EventRecurrence). */
export type EventRepeat = 'none' | 'weekly' | 'biweekly' | 'monthly';

/** The last repeat may lie at most this many months after the first event, like the API. */
export const MAX_REPEAT_MONTHS = 12;

/**
 * The start of every event a repeat makes, the first included, in the browser's (the club's) time: the API counts the
 * same way in Dutch time, so 20:00 stays 20:00 across summer time and the 31st becomes the month's last day.
 */
export function repeatStarts(start: Date, repeat: EventRepeat, until: Date | null): Date[] {
  const starts = [start];
  if (repeat === 'none' || !until) return starts;

  const last = endOfDay(until);
  const cap = endOfDay(addMonths(start, MAX_REPEAT_MONTHS));
  const limit = last < cap ? last : cap;
  for (let i = 1; ; i++) {
    const next =
      repeat === 'weekly' ? addDays(start, 7 * i) : repeat === 'biweekly' ? addDays(start, 14 * i) : addMonths(start, i);
    if (next > limit) break;
    starts.push(next);
  }
  return starts;
}

/** A plain date (yyyy-MM-dd) of the picked day, which the API reads as a club day. */
export function toPlainDate(day: Date): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${day.getFullYear()}-${pad(day.getMonth() + 1)}-${pad(day.getDate())}`;
}

function addDays(date: Date, days: number): Date {
  const next = new Date(date);
  next.setDate(next.getDate() + days);
  return next;
}

function addMonths(date: Date, months: number): Date {
  const next = new Date(date);
  next.setDate(1);
  next.setMonth(next.getMonth() + months);
  const lastDay = new Date(next.getFullYear(), next.getMonth() + 1, 0).getDate();
  next.setDate(Math.min(date.getDate(), lastDay));
  return next;
}

function endOfDay(date: Date): Date {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate(), 23, 59, 59, 999);
}
