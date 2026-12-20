import type { Locale } from '../i18n/locales';

// The store's addresses, in one place, so every part of it leads to the same pages. A bag's page
// (11.3b), the story and the contact page (11.3c) are built after the lists; until then their links
// lead to the store's own "not found", in the visitor's language. The store is not public before 11.7.

/** What the address of the list of bags holds: a search, the choice of a group and colours, and the page. */
export interface ListQuery {
  search?: string;
  group?: string;
  colours?: readonly string[];
  page?: number;
}

/** The search's name in the address, and so the header's field's, which a browser with no script sends itself. */
export const searchKey = 'q';

/**
 * The list's address after the language: every bag, or those a choice leaves. The ids are the API's
 * own, the same in every language, so the language switch keeps the choice. The first page has no
 * number, so it has one address.
 */
export function bagsPath({ search, group, colours = [], page = 1 }: ListQuery = {}): string {
  const query = [
    search && `${searchKey}=${encodeURIComponent(search)}`,
    group && `group=${encodeURIComponent(group)}`,
    colours.length > 0 && `colour=${colours.map(encodeURIComponent).join(',')}`,
    page > 1 && `page=${page}`,
  ].filter(Boolean);
  return query.length > 0 ? `/bags?${query.join('&')}` : '/bags';
}

export const links = {
  home: (locale: Locale) => `/${locale}`,
  bags: (locale: Locale, query?: ListQuery) => `/${locale}${bagsPath(query)}`,
  /** A bag in one of its patterns, by the model's number and the pattern's key (ADR 0060 point 11). */
  bag: (locale: Locale, number: number, key: number) => `/${locale}/bags/${number}?p=${key}`,
  story: (locale: Locale) => `/${locale}/story`,
  contact: (locale: Locale) => `/${locale}/contact`,
};

/**
 * Whether a link of the header leads to the page that is open: the same path and, in the list, the
 * same group, whatever is searched for in it and whatever colours and page are chosen.
 */
export function leadsHere(href: string, pathname: string, query: URLSearchParams): boolean {
  const [path, search] = href.split('?');
  return path === pathname && (new URLSearchParams(search).get('group') ?? '') === (query.get('group') ?? '');
}
