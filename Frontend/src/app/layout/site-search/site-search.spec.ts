import { buildSearchGroups, flattenMenu, matchPages, normalizeSearchText } from './site-search';

describe('site search helpers', () => {
  const menu = [
    {
      label: 'Algemeen',
      items: [
        { label: 'Evenementen', icon: 'pi pi-calendar', routerLink: '/events' },
        { label: 'Achievements', routerLink: '/achievements' },
        { label: 'Mijn Saldo', routerLink: '/orders/saldo' },
      ],
    },
    {
      label: 'Administratie',
      items: [
        { label: 'Achievements', routerLink: '/admin/achievements' },
        { label: 'Evenementen dubbel', routerLink: '/events' },
      ],
    },
  ];

  it('normalizes case and accents', () => {
    expect(normalizeSearchText('  Café ÉÉN ')).toBe('cafe een');
  });

  it('flattens the menu once per link and keeps the group', () => {
    const pages = flattenMenu(menu);
    expect(pages.map((p) => p.link)).toEqual(['/events', '/achievements', '/orders/saldo', '/admin/achievements']);
    expect(pages[3].group).toBe('Administratie');
  });

  it('matches pages case-insensitively, starting matches first', () => {
    const pages = flattenMenu(menu);
    expect(matchPages(pages, 'SALDO').map((p) => p.link)).toEqual(['/orders/saldo']);
    expect(matchPages(pages, 'ach').map((p) => p.link)).toEqual(['/achievements', '/admin/achievements']);
    expect(matchPages(pages, 'en').map((p) => p.label)[0]).toBe('Evenementen');
    expect(matchPages(pages, '   ')).toEqual([]);
    expect(matchPages(pages, 'e', 1)).toHaveLength(1);
  });

  it('groups results in order and drops empty groups', () => {
    const groups = buildSearchGroups([{ label: 'Evenementen', link: '/events' }], {
      query: 'ev',
      members: [{ id: 'u1', userName: 'eva', fullName: 'Eva B', profilePictureUrl: null }],
      events: [],
      quotes: [{ id: 'q1', snippet: 'Even dit', dateSaid: '2026-01-01T00:00:00Z' }],
      products: [{ id: 'p1', name: 'Evian', price: 1.5 }],
    });
    expect(groups.map((g) => g.kind)).toEqual(['page', 'member', 'quote', 'product']);
    expect(groups[1].items[0]).toMatchObject({ kind: 'member', id: 'u1', label: 'Eva B', detail: 'eva' });
    expect(groups[3].items[0].price).toBe(1.5);
    expect(buildSearchGroups([], null)).toEqual([]);
  });
});
