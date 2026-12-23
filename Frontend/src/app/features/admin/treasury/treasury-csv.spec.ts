import { treasuryCsv } from './treasury-csv';

describe('treasuryCsv', () => {
  it('writes the months and debtors for Dutch Excel', () => {
    const csv = treasuryCsv(
      {
        totalSaldo: 0, totalCredit: 0, totalDebt: 12.5,
        months: [{ month: '2026-12', revenue: 123.4, items: 80, topUps: 50, charges: 0 }],
        debtors: [{ userId: 'd', fullName: 'Daan "D" V', saldo: -12.5, lastOrderOn: '2026-12-20T20:00:00Z', archivedOn: null }],
      },
      { month: 'Maand', revenue: 'Omzet', items: 'Artikelen', topUps: 'Opgewaardeerd', charges: 'In rekening gebracht', name: 'Naam', saldo: 'Saldo', lastOrder: 'Laatste bestelling', archived: 'Gearchiveerd' },
    );

    expect(csv.startsWith('\uFEFF"Maand";"Omzet"')).toBe(true);
    expect(csv).toContain('"2026-12";123,40;80;50,00;0,00\r\n');
    expect(csv).toContain('"Daan ""D"" V";-12,50;2026-12-20;\r\n');
  });
});
