import { presetPeriod, toIsoDate } from './export-period';

describe('export period', () => {
  const today = new Date(2026, 0, 14, 21, 30);

  it('gives the whole current month, previous month and year', () => {
    const iso = (p: { from: Date | null; to: Date | null }) => [toIsoDate(p.from), toIsoDate(p.to)];
    expect(iso(presetPeriod('thisMonth', today))).toEqual(['2026-01-01', '2026-01-31']);
    expect(iso(presetPeriod('lastMonth', today))).toEqual(['2025-12-01', '2025-12-31']);
    expect(iso(presetPeriod('thisYear', today))).toEqual(['2026-01-01', '2026-12-31']);
    expect(iso(presetPeriod('lastMonth', new Date(2028, 2, 10)))).toEqual(['2028-02-01', '2028-02-29']);
  });

  it('leaves both sides open for "all" and "custom"', () => {
    expect(presetPeriod('all', today)).toEqual({ from: null, to: null });
    expect(presetPeriod('custom', today)).toEqual({ from: null, to: null });
  });

  it('formats local dates without shifting them to UTC', () => {
    expect(toIsoDate(new Date(2026, 6, 4, 0, 0))).toBe('2026-07-04');
    expect(toIsoDate(null)).toBeNull();
  });
});
