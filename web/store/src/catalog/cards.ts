import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import type { ColourCode, StoreCatalog, StoreOption, StoreTag, StoreText } from './catalog';
import type { StorePhoto } from './photos';

/**
 * A card of the store's home and lists: one bag of one model, as its photos show it (task 11.4i), so a
 * buyer sees every bag without opening one (11.0b, docs/design/store.md).
 */
export interface BagCard {
  price: CardPrice;
  /** The model's number, and the bag's in it: together its address and its code (ADR 0060 point 11). */
  number: number;
  key: number;
  name: StoreText;
  group: StoreTag | null;
  /** What it is made of, or nothing when the workshop has not said. */
  fabric: StoreOption | null;
  /** What is drawn on its cloth, or nothing said (ADR 0085): found and filtered by, never written on the card. */
  prints: readonly StoreTag[];
  /** Guessed from its main photo (ADR 0069), most first: found and filtered by, never written on the card. */
  colours: readonly ColourCode[];
  /** Said by the workshop to be sold out (ADR 0098): shown, and never put in a cart. */
  soldOut: boolean;
  /** Its main photo and the one under the pointer, or fewer (ADR 0068). */
  photos: readonly StorePhoto[];
  /** Every cloth the model is made in, its own among them, in the model's order, for the small circles. */
  cloths: readonly Cloth[];
}

/**
 * What a card says of its price (ADR 0079): the amount in Rial; `'ask'` for a model whose price the workshop
 * has not typed, beside others that have one; or nothing where no bag has any, as in Arabic and English,
 * whose catalog the API sends without prices (ADR 0060 point 15): the same line on every card would say
 * nothing.
 */
export type CardPrice = number | 'ask' | null;

/** One of a model's patterns as a card's small circle shows it: by its main photo, when it has one. */
export interface Cloth {
  key: number;
  photo: StorePhoto | null;
}

/** Every card of the store, in the catalog's order: the newest model first, its patterns together. */
export function cardsOf(catalog: StoreCatalog): BagCard[] {
  const groups = byNumber(catalog.groups);
  const fabrics = new Map(catalog.fabrics.map((fabric) => [fabric.id, fabric]));
  const prints = byNumber(catalog.prints);
  const priced = hasPrices(catalog);
  return catalog.bags.flatMap((bag) => {
    const cloths = bag.patterns.map((pattern) => ({ key: pattern.key, photo: pattern.photos[0] ?? null }));
    const group = bag.groupNumber === null ? null : (groups.get(bag.groupNumber) ?? null);
    return bag.patterns.map((pattern) => ({
      price: bag.price ?? (priced ? 'ask' : null),
      number: bag.number,
      key: pattern.key,
      name: bag.name,
      group,
      // The API lists every fabric its bags name (ADR 0060 point 9).
      fabric: pattern.fabricId === null ? null : (fabrics.get(pattern.fabricId) ?? null),
      prints: pattern.printNumbers.flatMap((number) => prints.get(number) ?? []),
      colours: pattern.colours,
      soldOut: pattern.isSoldOut,
      photos: pattern.photos,
      cloths,
    }));
  });
}

/** Whether the catalog has the price of any bag, and so something to order the list by. */
export function hasPrices(catalog: StoreCatalog): boolean {
  return catalog.bags.some((bag) => bag.price !== null);
}

/**
 * The first page's cards, `limit` at most. A model may have a dozen patterns, and the newest alone
 * would then fill the page; so each model gives its first pattern, the newest models first, then each
 * its second, until the page is full. A model's patterns still stand together.
 */
export function cardsForHome(cards: readonly BagCard[], limit: number): BagCard[] {
  const given = new Map<number, number>();
  return cards
    .map((card, place) => {
      const round = given.get(card.number) ?? 0;
      given.set(card.number, round + 1);
      return { card, place, round };
    })
    .sort((a, b) => a.round - b.round || a.place - b.place)
    .slice(0, limit)
    .sort((a, b) => a.place - b.place)
    .map(({ card }) => card);
}

/** A bag as its words name it: what it is made of, and its colours. */
export interface Pattern {
  fabric: StoreOption | null;
  colours: readonly ColourCode[];
}

/** A bag's colours in the page's words, «مشکی، سفید و قرمز», or nothing when none was guessed. */
export function coloursText(colours: readonly ColourCode[], words: Messages): string {
  const names = colours.map((colour) => words.colours[colour]);
  const last = names.pop();
  return last === undefined
    ? ''
    : names.length > 0
      ? `${names.join(words.join.between)}${words.join.last}${last}`
      : last;
}

/**
 * A bag's fabric and colours in the order the language says them: «برزنت سرمه‌ای و صورتی» in Persian and
 * Arabic, the colours after the cloth; «Navy and pink canvas» in English, before it. Either may be
 * missing; both missing is `null`. The fabric keeps the language it is written in, the colours are the
 * page's own words.
 */
export function namesOf(
  { fabric, colours }: Pattern,
  locale: Locale,
  words: Messages,
): { fabric: StoreText | null; colours: string; coloursFirst: boolean } | null {
  const said = coloursText(colours, words);
  if (!fabric && said === '') {
    return null;
  }
  return { fabric: fabric?.name ?? null, colours: said, coloursFirst: locale === 'en' };
}

/** A bag's name as plain text, for a page's title and a photo's words: its fabric and colours, or ''. */
export function patternText(pattern: Pattern, locale: Locale, words: Messages): string {
  const names = namesOf(pattern, locale, words);
  if (!names) {
    return '';
  }
  const parts = [names.fabric?.text ?? '', names.colours].filter((part) => part !== '');
  const text = (names.coloursFirst ? parts.reverse() : parts).join(' ');
  return names.coloursFirst ? upperFirst(text) : text;
}

/** A word that starts a line or a chip in English, «Navy»; Persian and Arabic have no capitals. */
export function upperFirst(text: string): string {
  return text.charAt(0).toUpperCase() + text.slice(1);
}

function byNumber(tags: readonly StoreTag[]): Map<number, StoreTag> {
  return new Map(tags.map((tag) => [tag.number, tag]));
}
