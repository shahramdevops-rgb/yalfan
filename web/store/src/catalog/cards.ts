import type { Locale } from '../i18n/locales';
import type { StoreCatalog, StoreOption, StoreText } from './catalog';
import type { StorePhoto } from './photos';

/**
 * A card of the store's home and lists: one pattern (a fabric and a colour) of one model, so a buyer
 * sees every bag without opening one (11.0b, docs/design/store.md).
 */
export interface BagCard {
  /** The model's number, and the pattern's key in it: together the bag's address (ADR 0060 point 11). */
  number: number;
  key: number;
  name: StoreText;
  group: StoreOption | null;
  fabric: StoreOption;
  colour: StoreOption;
  /** Its main photo and the one under the pointer, or fewer (ADR 0068). */
  photos: readonly StorePhoto[];
  /** Every cloth the model is made in, its own among them, in the model's order, for the small circles. */
  cloths: readonly Cloth[];
}

/** One of a model's patterns as a card's small circle shows it: by its main photo, when it has one. */
export interface Cloth {
  key: number;
  photo: StorePhoto | null;
}

/** Every card of the store, in the catalog's order: the newest model first, its patterns together. */
export function cardsOf(catalog: StoreCatalog): BagCard[] {
  const groups = byId(catalog.groups);
  const fabrics = byId(catalog.fabrics);
  const colours = byId(catalog.colours);
  return catalog.bags.flatMap((bag) => {
    const cloths = bag.patterns.map((pattern) => ({ key: pattern.key, photo: pattern.photos[0] ?? null }));
    return bag.patterns.flatMap((pattern) => {
      const fabric = fabrics.get(pattern.fabricId);
      const colour = colours.get(pattern.colourId);
      // The API lists every fabric and colour its patterns name (ADR 0060 point 9).
      if (!fabric || !colour) {
        return [];
      }
      const group = bag.groupId === null ? null : (groups.get(bag.groupId) ?? null);
      return [
        {
          number: bag.number,
          key: pattern.key,
          name: bag.name,
          group,
          fabric,
          colour,
          photos: pattern.photos,
          cloths,
        },
      ];
    });
  });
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

/** A pattern: a fabric in a colour. */
export type Pattern = Pick<BagCard, 'fabric' | 'colour'>;

/**
 * A pattern's two names in the order the language says them: «جیر قهوه‌ای» in Persian and Arabic, the
 * colour after the cloth; «Brown suede» in English, the colour before it.
 */
export function namesOf({ fabric, colour }: Pattern, locale: Locale): [StoreText, StoreText] {
  return locale === 'en' ? [colour.name, fabric.name] : [fabric.name, colour.name];
}

/** A pattern's name as plain text, for a page's title. */
export function patternText(pattern: Pattern, locale: Locale): string {
  return namesOf(pattern, locale)
    .map((name) => name.text)
    .join(' ');
}

function byId(options: readonly StoreOption[]): Map<string, StoreOption> {
  return new Map(options.map((option) => [option.id, option]));
}
