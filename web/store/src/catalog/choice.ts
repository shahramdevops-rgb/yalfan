import type { Locale } from '../i18n/locales';
import { searchKey, type ListQuery } from '../shell/links';
import type { BagCard } from './cards';
import type { StoreCatalog, StoreOption } from './catalog';
import { searchText } from './search';

// What a visitor has searched for and chosen in the list of bags. It lives in the address alone (the brief), so a
// filtered list can be sent to someone, Back returns to it, and the server draws it whole.

/** How many cards a page of the list holds: full rows at two, four and five across. */
export const cardsPerPage = 40;

/** The address's query, as Next.js hands it to a page. */
export type AddressQuery = Record<string, string | string[] | undefined>;

export interface Choice {
  /** The words searched for, as typed (search.ts), or nothing. */
  search: string;
  /** One group, or every bag. */
  group: StoreOption | null;
  /** Any of these colours, or every one when none is chosen. */
  colours: StoreOption[];
}

/**
 * The choice an address names. What the catalog does not have (a mistyped id, a group switched off
 * since the link was sent) is left out, so an old link still opens the bags there are. The colours
 * come in the catalog's order, however the address has them, so a choice has one address.
 */
export function choiceIn(query: AddressQuery, catalog: StoreCatalog): Choice {
  const groupId = first(query.group).toLowerCase();
  const colourIds = new Set(first(query.colour).toLowerCase().split(','));
  return {
    search: searchText(first(query[searchKey])),
    group: catalog.groups.find((group) => group.id === groupId) ?? null,
    colours: catalog.colours.filter((colour) => colourIds.has(colour.id)),
  };
}

/** The cards of the chosen group and colours, among those a search has found (or every one). */
export function cardsIn(cards: readonly BagCard[], { group, colours }: Pick<Choice, 'group' | 'colours'>): BagCard[] {
  const colourIds = new Set(colours.map((colour) => colour.id));
  return cards.filter(
    (card) => (!group || card.group?.id === group.id) && (colourIds.size === 0 || colourIds.has(card.colour.id)),
  );
}

/**
 * The groups to choose from: those a search has found a bag in, so no group offered leads to an empty
 * list, and the one already chosen. With no search, every group the store shows.
 */
export function groupsToChoose(cards: readonly BagCard[], choice: Choice, catalog: StoreCatalog): StoreOption[] {
  const found = new Set(cards.map((card) => card.group?.id));
  return catalog.groups.filter((group) => found.has(group.id) || group.id === choice.group?.id);
}

/**
 * The colours to choose from: those the chosen group is made in, so no colour offered leads to an
 * empty list, and those already chosen, so each can be taken off again. In the alphabet of the page's
 * language, where a visitor looks for one among many.
 */
export function coloursToChoose(cards: readonly BagCard[], choice: Choice, locale: Locale): StoreOption[] {
  const inGroup = cardsIn(cards, { group: choice.group, colours: [] }).map((card) => card.colour);
  const offered = new Map([...inGroup, ...choice.colours].map((colour) => [colour.id, colour]));
  return [...offered.values()].sort((a, b) => a.name.text.localeCompare(b.name.text, locale));
}

/** The list's address with another group, keeping of the chosen colours those that group is made in. */
export function withGroup(cards: readonly BagCard[], choice: Choice, group: StoreOption | null): ListQuery {
  const made = new Set(cardsIn(cards, { group, colours: [] }).map((card) => card.colour.id));
  return queryOf({ ...choice, group, colours: choice.colours.filter((colour) => made.has(colour.id)) });
}

/** The list's address with a colour added to the choice, or taken off it. */
export function withColour(catalog: StoreCatalog, choice: Choice, colour: StoreOption): ListQuery {
  const chosen = new Set(choice.colours.map((each) => each.id));
  if (!chosen.delete(colour.id)) {
    chosen.add(colour.id);
  }
  return queryOf({ ...choice, colours: catalog.colours.filter((each) => chosen.has(each.id)) });
}

/** The list's address with the search taken off and the rest of the choice kept. */
export function withoutSearch(choice: Choice): ListQuery {
  return queryOf({ ...choice, search: '' });
}

/** The list's address with the group and colours taken off and the search kept. */
export function withoutFilters({ search }: Choice): ListQuery {
  return queryOf({ search, group: null, colours: [] });
}

export function queryOf({ search, group, colours }: Choice, page = 1): ListQuery {
  return { search: search || undefined, group: group?.id, colours: colours.map((colour) => colour.id), page };
}

/**
 * The list's address for search engines: the group and the page. A choice of colours is the same
 * bags again, fewer of them, so it points to its group's list rather than being a page of its own. A
 * search has none: its page asks not to be kept at all (the list's metadata).
 */
export function canonicalQuery({ group, colours }: Choice, page: number): ListQuery {
  return queryOf({ search: '', group, colours: [] }, colours.length > 0 ? 1 : page);
}

/**
 * What a link to a list tells a search engine: not to follow one that has colours chosen or a search,
 * whichever link it is (a colour, a group that keeps the colours, the next page, another language),
 * since every mix of colours and every word would be an address to crawl for the same bags.
 */
export function relOf({ search, colours = [] }: ListQuery): 'nofollow' | undefined {
  return search || colours.length > 0 ? 'nofollow' : undefined;
}

export interface ListPage {
  /** The cards of this page. */
  shown: BagCard[];
  page: number;
  pages: number;
}

/** One page of the list. A page past the last, from an old link, opens the last there is. */
export function pageIn(query: AddressQuery, cards: readonly BagCard[]): ListPage {
  const pages = Math.max(1, Math.ceil(cards.length / cardsPerPage));
  const asked = /^\d{1,6}$/.test(first(query.page)) ? Number(first(query.page)) : 1;
  const page = Math.min(Math.max(asked, 1), pages);
  return { shown: cards.slice((page - 1) * cardsPerPage, page * cardsPerPage), page, pages };
}

/** A name's value in the address: the first when it is there more than once, `''` when it is not. */
export function first(value: string | string[] | undefined): string {
  return (Array.isArray(value) ? value[0] : value) ?? '';
}
