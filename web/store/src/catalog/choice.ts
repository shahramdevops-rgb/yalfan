import { searchKey, type ListQuery } from '../shell/links';
import { hasPrices, type BagCard } from './cards';
import type { ColourCode, StoreCatalog, StoreOption } from './catalog';
import { searchText } from './search';

// What a visitor has searched for and chosen in the list of bags. It lives in the address alone (the brief), so a
// filtered list can be sent to someone, Back returns to it, and the server draws it whole.

/** How many cards a page of the list holds: full rows at two and four across. */
export const cardsPerPage = 40;

/** The address's query, as Next.js hands it to a page. */
export type AddressQuery = Record<string, string | string[] | undefined>;

/**
 * The orders of the list, as the address names them (task 11.5): the cheapest first or the dearest. With
 * none, the newest first, the catalog's own.
 */
export const priceOrders = ['cheap', 'dear'] as const;
export type PriceOrder = (typeof priceOrders)[number];

export interface Choice {
  /** The words searched for, as typed (search.ts), or nothing. */
  search: string;
  /** One group, or every bag. */
  group: StoreOption | null;
  /** Any of these colours, or every one when none is chosen. */
  colours: ColourCode[];
  /** By price, or `null` for the newest first. */
  sort: PriceOrder | null;
}

/**
 * The choice an address names. What the catalog does not have (a mistyped id or colour, a group switched
 * off since the link was sent, an order by price in a language with none) is left out, so an old link still
 * opens the bags there are. The colours
 * come in the catalog's order, the thirteen's own (ADR 0069), however the address has them, so a choice
 * has one address.
 */
export function choiceIn(query: AddressQuery, catalog: StoreCatalog): Choice {
  const groupId = first(query.group).toLowerCase();
  const asked = new Set(first(query.colour).toLowerCase().split(','));
  const sort = priceOrders.find((order) => order === first(query.sort)) ?? null;
  return {
    search: searchText(first(query[searchKey])),
    group: catalog.groups.find((group) => group.id === groupId) ?? null,
    colours: catalog.colours.filter((colour) => asked.has(colour)),
    sort: hasPrices(catalog) ? sort : null,
  };
}

/**
 * The cards of the chosen group and colours, among those a search has found (or every one): a bag of
 * any colour chosen, among the up to three guessed from its photo.
 */
export function cardsIn(cards: readonly BagCard[], { group, colours }: Pick<Choice, 'group' | 'colours'>): BagCard[] {
  const chosen = new Set(colours);
  return cards.filter(
    (card) =>
      (!group || card.group?.id === group.id) &&
      (chosen.size === 0 || card.colours.some((colour) => chosen.has(colour))),
  );
}

/**
 * The cards in the order chosen. By price, those whose price is asked of the workshop come last either
 * way, since they are neither cheap nor dear; the same price keeps the newest first, and a model's bags,
 * all of one price, together.
 */
export function inOrder(cards: readonly BagCard[], sort: PriceOrder | null): BagCard[] {
  if (sort === null) {
    return [...cards];
  }
  const priceOf = (card: BagCard) => (typeof card.price === 'number' ? card.price : null);
  return [...cards].sort((a, b) => {
    const [one, other] = [priceOf(a), priceOf(b)];
    if (one === null || other === null) {
      return Number(one === null) - Number(other === null);
    }
    return sort === 'cheap' ? one - other : other - one;
  });
}

/**
 * Whether an order by price is offered: when the cards, whatever group and colours are chosen, have two
 * prices to put in order, or one is chosen already, so it can be taken off.
 */
export function offersOrder(cards: readonly BagCard[], { sort }: Pick<Choice, 'sort'>): boolean {
  return (
    sort !== null || new Set(cards.map((card) => card.price).filter((price) => typeof price === 'number')).size > 1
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
 * The colours to choose from: those of the chosen group's bags, so no colour offered leads to an empty
 * list, and those already chosen, so each can be taken off again. In the thirteen's own order, black to
 * purple (ADR 0069), the same in every language.
 */
export function coloursToChoose(cards: readonly BagCard[], choice: Choice, catalog: StoreCatalog): ColourCode[] {
  const offered = new Set([
    ...cardsIn(cards, { group: choice.group, colours: [] }).flatMap((card) => card.colours),
    ...choice.colours,
  ]);
  return catalog.colours.filter((colour) => offered.has(colour));
}

/** The list's address with another group, keeping of the chosen colours those of that group's bags. */
export function withGroup(cards: readonly BagCard[], choice: Choice, group: StoreOption | null): ListQuery {
  const made = new Set(cardsIn(cards, { group, colours: [] }).flatMap((card) => card.colours));
  return queryOf({ ...choice, group, colours: choice.colours.filter((colour) => made.has(colour)) });
}

/** The list's address with a colour added to the choice, or taken off it. */
export function withColour(catalog: StoreCatalog, choice: Choice, colour: ColourCode): ListQuery {
  const chosen = new Set(choice.colours);
  if (!chosen.delete(colour)) {
    chosen.add(colour);
  }
  return queryOf({ ...choice, colours: catalog.colours.filter((each) => chosen.has(each)) });
}

/** The list's address in another order, the rest of the choice kept. */
export function withOrder(choice: Choice, sort: PriceOrder | null): ListQuery {
  return queryOf({ ...choice, sort });
}

/** The list's address with the search taken off and the rest of the choice kept. */
export function withoutSearch(choice: Choice): ListQuery {
  return queryOf({ ...choice, search: '' });
}

/** The list's address with the group and colours taken off, the search and the order kept. */
export function withoutFilters({ search, sort }: Choice): ListQuery {
  return queryOf({ search, group: null, colours: [], sort });
}

export function queryOf({ search, group, colours, sort }: Choice, page = 1): ListQuery {
  return { search: search || undefined, group: group?.id, colours, sort: sort ?? undefined, page };
}

/**
 * The list's address for search engines: the group and the page. A choice of colours is the same
 * bags again, fewer of them, and an order by price the same bags moved about, so each points to its
 * group's list rather than being a page of its own. A search has none: its page asks not to be kept at
 * all (the list's metadata).
 */
export function canonicalQuery({ group, colours, sort }: Choice, page: number): ListQuery {
  return queryOf({ search: '', group, colours: [], sort: null }, colours.length > 0 || sort !== null ? 1 : page);
}

/**
 * What a link to a list tells a search engine: not to follow one that has colours chosen, an order by
 * price or a search, whichever link it is (a colour, a group that keeps the colours, the next page, another language),
 * since every mix of colours and every word would be an address to crawl for the same bags.
 */
export function relOf({ search, colours = [], sort }: ListQuery): 'nofollow' | undefined {
  return search || sort || colours.length > 0 ? 'nofollow' : undefined;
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
