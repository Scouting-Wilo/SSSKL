import { Treasury } from '../services/admin-overview.service';

/** A Dutch Excel-friendly CSV: semicolons, decimal commas, quoted text, and a BOM so Excel reads UTF-8. */
export function treasuryCsv(treasury: Treasury, labels: {
  month: string; revenue: string; items: string; topUps: string; charges: string;
  name: string; saldo: string; lastOrder: string; archived: string;
}): string {
  const money = (value: number) => value.toFixed(2).replace('.', ',');
  const text = (value: string) => `"${value.replaceAll('"', '""')}"`;
  const lines = [
    [labels.month, labels.revenue, labels.items, labels.topUps, labels.charges].map(text).join(';'),
    ...treasury.months.map((m) => [text(m.month), money(m.revenue), String(m.items), money(m.topUps), money(m.charges)].join(';')),
    '',
    [labels.name, labels.saldo, labels.lastOrder, labels.archived].map(text).join(';'),
    ...treasury.debtors.map((d) =>
      [text(d.fullName), money(d.saldo), d.lastOrderOn ? d.lastOrderOn.slice(0, 10) : '', d.archivedOn ? d.archivedOn.slice(0, 10) : ''].join(';'),
    ),
  ];
  return '\uFEFF' + lines.join('\r\n') + '\r\n';
}
