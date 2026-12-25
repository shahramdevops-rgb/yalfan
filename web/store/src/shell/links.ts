import type { Locale } from '../i18n/locales';

// The store's addresses, in one place, so every part of it leads to the same pages. The store is not
// public before 11.7.

/** What the address of the list of bags holds: a search, the choice of a group, prints and colours, its order, the page. */
export interface ListQuery {
  search?: string;
  group?: string;
  prints?: readonly string[];
  colours?: readonly string[];
  /** The order the list is in, when it is not the newest first. */
  sort?: string;
  page?: number;
}

/** The search's name in the address, and so the header's field's, which a browser with no script sends itself. */
export const searchKey = 'q';

/**
 * The list's address after the language: every bag, or those a choice leaves. The ids are the API's
 * own, the same in every language, so the language switch keeps the choice. The first page has no
 * number, so it has one address.
 */
export function bagsPath({ search, group, prints = [], colours = [], sort, page = 1 }: ListQuery = {}): string {
  const query = [
    search && `${searchKey}=${encodeURIComponent(search)}`,
    group && `group=${encodeURIComponent(group)}`,
    prints.length > 0 && `print=${prints.map(encodeURIComponent).join(',')}`,
    colours.length > 0 && `colour=${colours.map(encodeURIComponent).join(',')}`,
    sort && `sort=${encodeURIComponent(sort)}`,
    page > 1 && `page=${page}`,
  ].filter(Boolean);
  return query.length > 0 ? `/bags?${query.join('&')}` : '/bags';
}

/**
 * What a list's address holds, read back from its query as it is written, for a part of the page that has the
 * address alone (the language switch). Several prints or colours stand in one value, a comma between them.
 */
export function listQueryIn(query: URLSearchParams): ListQuery {
  const several = (name: string) => (query.get(name) ?? '').split(',').filter((each) => each !== '');
  return {
    search: query.get(searchKey) ?? undefined,
    group: query.get('group') ?? undefined,
    prints: several('print'),
    colours: several('colour'),
    sort: query.get('sort') ?? undefined,
  };
}

/** In a bag's address, the name of the bag of the model chosen, by its number in the model. */
export const patternKey = 'p';
/** In a bag's address, the name of the size chosen, by its place among the model's sizes, from 1. */
export const sizeKey = 's';

/**
 * A bag's address after the language: the model's number, and one of its bags by that bag's number in
 * the model (task 11.4i), in one of the model's sizes, `/bags/109?p=2&s=2`. With no `key` it is the model
 * itself, the one address a search engine keeps of it. The first size has no number, so a bag in it has
 * one address, as the list's first page has.
 */
export function bagPath(number: number, key?: number, size = 1): string {
  if (key === undefined) {
    return `/bags/${number}`;
  }
  return `/bags/${number}?${patternKey}=${key}${size > 1 ? `&${sizeKey}=${size}` : ''}`;
}

/** The story's and the contact page's addresses after the language (task 11.3c). */
export const storyPath = '/story';
export const contactPath = '/contact';

export const links = {
  home: (locale: Locale) => `/${locale}`,
  bags: (locale: Locale, query?: ListQuery) => `/${locale}${bagsPath(query)}`,
  /** One of a model's bags, in its first size or in the one at that place among the model's. */
  bag: (locale: Locale, number: number, key: number, size?: number) => `/${locale}${bagPath(number, key, size)}`,
  story: (locale: Locale) => `/${locale}${storyPath}`,
  contact: (locale: Locale) => `/${locale}${contactPath}`,
};

/**
 * Whether a link of the header leads to the page that is open: the same path and, in the list, the
 * same group, whatever is searched for in it and whatever prints, colours and page are chosen.
 */
export function leadsHere(href: string, pathname: string, query: URLSearchParams): boolean {
  const [path, search] = href.split('?');
  return path === pathname && (new URLSearchParams(search).get('group') ?? '') === (query.get('group') ?? '');
}
