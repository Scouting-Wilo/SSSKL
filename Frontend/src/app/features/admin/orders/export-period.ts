/** Quick choices in the export dialog; `custom` (no chip lit) is any other pair of dates. */
export type ExportPeriodPreset = 'thisMonth' | 'lastMonth' | 'thisYear' | 'all' | 'custom';

export interface ExportPeriod {
  from: Date | null;
  to: Date | null;
}

/** The days a preset covers, counted from `today` (local dates; `to` is inclusive). `custom` keeps nothing. */
export function presetPeriod(preset: ExportPeriodPreset, today: Date): ExportPeriod {
  const year = today.getFullYear();
  const month = today.getMonth();
  switch (preset) {
    case 'thisMonth':
      return { from: new Date(year, month, 1), to: new Date(year, month + 1, 0) };
    case 'lastMonth':
      return { from: new Date(year, month - 1, 1), to: new Date(year, month, 0) };
    case 'thisYear':
      return { from: new Date(year, 0, 1), to: new Date(year, 11, 31) };
    default:
      return { from: null, to: null };
  }
}

/** A date picker's value as the API's club day (yyyy-MM-dd), from its local date parts. */
export function toIsoDate(date: Date | null): string | null {
  if (!date) {
    return null;
  }
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}
