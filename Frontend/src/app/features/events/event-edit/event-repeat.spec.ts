import { repeatStarts, toPlainDate } from './event-repeat';

describe('repeatStarts', () => {
  const start = new Date(2027, 0, 5, 20, 0);

  it('gives only the first event without a repeat', () => {
    expect(repeatStarts(start, 'none', new Date(2027, 5, 1))).toEqual([start]);
    expect(repeatStarts(start, 'weekly', null)).toEqual([start]);
  });

  it('repeats every week up to and including the last day', () => {
    const starts = repeatStarts(start, 'weekly', new Date(2027, 0, 26));
    expect(starts.map(toPlainDate)).toEqual(['2027-01-05', '2027-01-12', '2027-01-19', '2027-01-26']);
    expect(starts.every((s) => s.getHours() === 20)).toBe(true);
  });

  it('skips a week for every two weeks', () => {
    expect(repeatStarts(start, 'biweekly', new Date(2027, 1, 1)).map(toPlainDate)).toEqual(['2027-01-05', '2027-01-19']);
  });

  it('keeps the 31st or takes the last day of a shorter month', () => {
    const end = new Date(2027, 0, 31, 19, 0);
    expect(repeatStarts(end, 'monthly', new Date(2027, 3, 30)).map(toPlainDate)).toEqual([
      '2027-01-31',
      '2027-02-28',
      '2027-03-31',
      '2027-04-30',
    ]);
  });

  it('stops a year on', () => {
    expect(repeatStarts(start, 'weekly', new Date(2030, 0, 1))).toHaveLength(53);
  });
});
