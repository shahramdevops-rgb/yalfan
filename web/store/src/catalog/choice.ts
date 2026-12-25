import { addressOf, numberNamed, searchKey, type ListQuery } from '../shell/links';
import { hasPrices, type BagCard } from './cards';
import type { ColourCode, StoreCatalog, StoreTag } from './catalog';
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
  group: StoreTag | null;
  /** Any of these prints (ADR 0085), or every bag, those with none said among them, when none is chosen. */
  prints: StoreTag[];
  /** Any of these colours, or every one when none is chosen. */
  colours: ColourCode[];
  /** By price, or `null` for the newest first. */
  sort: PriceOrder | null;
}

/**
 * The choice an address names. What the catalog does not have (a mistyped number or colour, a group switched
 * off since the link was sent, an order by price in a language with none) is left out, so an old link still
 * opens the bags there are. The prints and the colours come in the catalog's order, the colours' being the
 * thirteen's own (ADR 0069), however the address has them, so a choice has one address.
 */
export function choiceIn(query: AddressQuery, catalog: StoreCatalog): Choice {
  const askedGroup = numberNamed(first(query.group));
  const askedPrints = new Set(first(query.print).split(',').map(numberNamed));
  const asked = new Set(first(query.colour).toLowerCase().split(','));
  const sort = priceOrders.find((order) => order === first(query.sort)) ?? null;
  return {
    search: searchText(first(query[searchKey])),
    group: catalog.groups.find((group) => group.number === askedGroup) ?? null,
    prints: catalog.prints.filter((print) => askedPrints.has(print.number)),
    colours: catalog.colours.filter((colour) => asked.has(colour)),
    sort: hasPrices(catalog) ? sort : null,
  };
}

/**
 * The cards of the chosen group, prints and colours, among those a search has found (or every one): a bag
 * with any print chosen, and of any colour chosen, among the up to three guessed from its photo.
 */
export function cardsIn(
  cards: readonly BagCard[],
  { group, prints, colours }: Pick<Choice, 'group' | 'prints' | 'colours'>,
): BagCard[] {
  const printNumbers = new Set(prints.map((print) => print.number));
  const chosen = new Set(colours);
  return cards.filter(
    (card) =>
      (!group || card.group?.number === group.number) &&
      (printNumbers.size === 0 || card.prints.some((print) => printNumbers.has(print.number))) &&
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
 * Whether an order by price is offered: when the cards, whatever group, prints and colours are chosen, have two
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
export function groupsToChoose(cards: readonly BagCard[], choice: Choice, catalog: StoreCatalog): StoreTag[] {
  const found = new Set(cards.map((card) => card.group?.number));
  return catalog.groups.filter((group) => found.has(group.number) || group.number === choice.group?.number);
}

/**
 * The prints to choose from: those of the chosen group's bags, whatever colours are chosen, and those already
 * chosen, so each can be taken off again. None where every bag of the group has each of them, since choosing
 * would change nothing; one print alone is a choice when some bags are without it, as most have none said.
 */
export function printsToChoose(cards: readonly BagCard[], choice: Choice, catalog: StoreCatalog): StoreTag[] {
  const ofGroup = cardsIn(cards, { group: choice.group, prints: [], colours: [] }).map(
    (card) => new Set(card.prints.map((print) => print.number)),
  );
  const chosen = new Set(choice.prints.map((print) => print.number));
  const offered = catalog.prints.filter(
    (print) => chosen.has(print.number) || ofGroup.some((has) => has.has(print.number)),
  );
  const narrows = offered.some((print) => chosen.has(print.number) || ofGroup.some((has) => !has.has(print.number)));
  return narrows ? offered : [];
}

/**
 * The colours to choose from: those of the chosen group's bags with the chosen prints, so no colour offered
 * leads to an empty list, and those already chosen, so each can be taken off again. In the thirteen's own
 * order, black to purple (ADR 0069), the same in every language.
 */
export function coloursToChoose(cards: readonly BagCard[], choice: Choice, catalog: StoreCatalog): ColourCode[] {
  const offered = new Set([
    ...cardsIn(cards, { ...choice, colours: [] }).flatMap((card) => card.colours),
    ...choice.colours,
  ]);
  return catalog.colours.filter((colour) => offered.has(colour));
}

/** The list's address with another group, keeping of the chosen prints and colours those of that group's bags. */
export function withGroup(cards: readonly BagCard[], choice: Choice, group: StoreTag | null): ListQuery {
  const made = new Set(
    cardsIn(cards, { group, prints: [], colours: [] }).flatMap((card) => card.prints.map((print) => print.number)),
  );
  return withPrints(
    cards,
    { ...choice, group },
    choice.prints.filter((print) => made.has(print.number)),
  );
}

/**
 * The list's address with a print added to the choice, or taken off it, keeping of the chosen colours those the
 * bags it leaves have.
 */
export function withPrint(
  cards: readonly BagCard[],
  catalog: StoreCatalog,
  choice: Choice,
  print: StoreTag,
): ListQuery {
  const chosen = new Set(choice.prints.map((each) => each.number));
  if (!chosen.delete(print.number)) {
    chosen.add(print.number);
  }
  return withPrints(
    cards,
    choice,
    catalog.prints.filter((each) => chosen.has(each.number)),
  );
}

/** With these prints, and of the chosen colours those their bags have: a list is never left empty by a choice. */
function withPrints(cards: readonly BagCard[], choice: Choice, prints: StoreTag[]): ListQuery {
  const made = new Set(cardsIn(cards, { group: choice.group, prints, colours: [] }).flatMap((card) => card.colours));
  return queryOf({ ...choice, prints, colours: choice.colours.filter((colour) => made.has(colour)) });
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

/** The list's address with the group, prints and colours taken off, the search and the order kept. */
export function withoutFilters({ search, sort }: Choice): ListQuery {
  return queryOf({ search, group: null, prints: [], colours: [], sort });
}

export function queryOf({ search, group, prints, colours, sort }: Choice, page = 1): ListQuery {
  return {
    search: search || undefined,
    group: group ? addressOf(group) : undefined,
    prints: prints.map(addressOf),
    colours,
    sort: sort ?? undefined,
    page,
  };
}

/**
 * What the list is of, when that is one print or one colour of every bag and nothing else is chosen: «کیف
 * پلنگی», «کیف زرد», the words people search for (task 11.6, ADR 0088). An order by price changes the bags'
 * places, not what they are, so it is still that list.
 */
export type Subject = { print: StoreTag } | { colour: ColourCode };

export function subjectOf({ search, group, prints, colours }: Choice): Subject | null {
  const [print] = prints;
  const [colour] = colours;
  if (search !== '' || group || prints.length + colours.length !== 1) {
    return null;
  }
  return print ? { print } : colour ? { colour } : null;
}

/**
 * The fewest bags for which one print's or one colour's list is a page of its own to a search engine: a full row
 * of the grid. Fewer would say little more than those bags' own pages do.
 */
export const fewestOfASubject = 4;

/**
 * The lists of one print and of one colour that are pages of their own, for the sitemap: the prints, then the
 * colours, each in the catalog's order.
 */
export function subjectLists(catalog: StoreCatalog, cards: readonly BagCard[]): ListQuery[] {
  const nothing: Choice = { search: '', group: null, prints: [], colours: [], sort: null };
  return [
    ...catalog.prints.map((print) => ({ ...nothing, prints: [print] })),
    ...catalog.colours.map((colour) => ({ ...nothing, colours: [colour] })),
  ]
    .filter((choice) => cardsIn(cards, choice).length >= fewestOfASubject)
    .map((choice) => queryOf(choice));
}

/**
 * The list's address for search engines: the group and the page, or one print or one colour of every bag, when
 * it has bags enough (`subjectOf`). Any other choice of prints or colours is the same bags again, fewer of them,
 * and an order by price the same bags moved about, so each points to the list without it rather than being a page
 * of its own. A search has none: its page asks not to be kept at all (the list's metadata). `count` is how many
 * bags the choice leaves.
 */
export function canonicalQuery(choice: Choice, page: number, count: number): ListQuery {
  const { group, prints, colours, sort } = choice;
  const own = subjectOf(choice) !== null && count >= fewestOfASubject;
  const narrowed = !own && prints.length + colours.length > 0;
  return queryOf(
    { search: '', group, prints: own ? prints : [], colours: own ? colours : [], sort: null },
    narrowed || sort !== null ? 1 : page,
  );
}

/**
 * What a link to a list tells a search engine: to follow it to every bag, a group's, and one print's or one
 * colour's; not one that has more of them chosen, or a group with them, an order by price or a search, whichever
 * link it is (a colour, a group that keeps the colours, the next page, another language), since every mix of them
 * and every word would be an address to crawl for the same bags.
 */
export function relOf({ search, group, prints = [], colours = [], sort }: ListQuery): 'nofollow' | undefined {
  const chosen = prints.length + colours.length;
  return search || sort || chosen > 1 || (group && chosen > 0) ? 'nofollow' : undefined;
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
