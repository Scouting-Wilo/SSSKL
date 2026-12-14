import { MenuItem } from '@openng/optimus-ui/api';
import { SearchResultsDto } from '../../core/models/search.model';

/** A page from the menu that the search can open. */
export interface SearchPage {
  label: string;
  icon?: string;
  /** The menu group ("Algemeen", "Administratie"), to tell pages with the same name apart. */
  group?: string;
  link: string;
}

export type SearchResultKind = 'page' | 'member' | 'event' | 'quote' | 'product';

/** One selectable row of the search dialog. */
export interface SearchResultItem {
  kind: SearchResultKind;
  id: string;
  label: string;
  detail?: string;
  icon?: string;
  imageUrl?: string | null;
  /** Page link (pages only). */
  link?: string;
  date?: string;
  price?: number;
}

export interface SearchResultGroup {
  kind: SearchResultKind;
  items: SearchResultItem[];
}

/** Lower case without accents, so "cafe" finds "Café". */
export function normalizeSearchText(text: string): string {
  return text
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')
    .toLowerCase()
    .trim();
}

/** The pages (with a link) of a menu, once per link. */
export function flattenMenu(menu: MenuItem[]): SearchPage[] {
  const pages: SearchPage[] = [];
  const seen = new Set<string>();
  const visit = (items: MenuItem[] | undefined, group?: string) => {
    for (const item of items ?? []) {
      const link = typeof item.routerLink === 'string' ? item.routerLink : null;
      if (link && item.label && !seen.has(link)) {
        seen.add(link);
        pages.push({ label: item.label, icon: item.icon, group, link });
      }
      if (item.items) visit(item.items, item.label ?? group);
    }
  };
  visit(menu);
  return pages;
}

/** Pages whose name contains the query; pages starting with it first. */
export function matchPages(pages: SearchPage[], query: string, take = 5): SearchPage[] {
  const q = normalizeSearchText(query);
  if (!q) return [];
  return pages
    .map((page) => ({ page, index: normalizeSearchText(page.label).indexOf(q) }))
    .filter((m) => m.index >= 0)
    .sort((a, b) => (a.index === 0 ? 0 : 1) - (b.index === 0 ? 0 : 1))
    .slice(0, take)
    .map((m) => m.page);
}

/** The dialog's groups in display order; empty groups are left out. */
export function buildSearchGroups(pages: SearchPage[], results: SearchResultsDto | null): SearchResultGroup[] {
  const groups: SearchResultGroup[] = [
    {
      kind: 'page',
      items: pages.map((p) => ({ kind: 'page', id: p.link, label: p.label, detail: p.group, icon: p.icon, link: p.link })),
    },
    {
      kind: 'member',
      items: (results?.members ?? []).map((m) => ({
        kind: 'member',
        id: m.id,
        label: m.fullName,
        detail: m.userName,
        imageUrl: m.profilePictureUrl,
        icon: 'pi pi-user',
      })),
    },
    {
      kind: 'event',
      items: (results?.events ?? []).map((e) => ({
        kind: 'event',
        id: e.id,
        label: e.title,
        detail: e.locationName ?? undefined,
        date: e.startDateTime,
        icon: 'pi pi-calendar',
      })),
    },
    {
      kind: 'quote',
      items: (results?.quotes ?? []).map((q) => ({
        kind: 'quote',
        id: q.id,
        label: q.snippet,
        date: q.dateSaid,
        icon: 'pi pi-comment',
      })),
    },
    {
      kind: 'product',
      items: (results?.products ?? []).map((p) => ({
        kind: 'product',
        id: p.id,
        label: p.name,
        price: p.price,
        icon: 'pi pi-box',
      })),
    },
  ];
  return groups.filter((g) => g.items.length > 0);
}
