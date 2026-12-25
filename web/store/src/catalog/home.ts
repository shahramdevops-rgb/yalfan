import { cardsForHome, type BagCard } from './cards';
import type { StoreCatalog, StoreTag } from './catalog';
import type { StorePhoto } from './photos';

// What the first page shows of the store's bags (task 11.4h, ADR 0087), chosen from the photos the workshop
// has already put in, so the page is whole on the day it opens and changes with the bags. A photo of the
// workshop's own, put in a place of the page in the panel, is shown there instead.

/** How many bags the first page holds: two full rows of four, four of two on a phone. */
export const homeCards = 8;
/** How many prints: one row of six, two of three on a phone. */
export const homePrints = 6;

/** The photo at the top of the page: the workshop's own, or a bag's first with the bag it opens. */
export type TopPhoto = { photo: StorePhoto; card: BagCard | null };

export function topPhotoOf(catalog: StoreCatalog, cards: readonly BagCard[]): TopPhoto | null {
  if (catalog.page.top) {
    return { photo: catalog.page.top, card: null };
  }
  for (const card of cards) {
    const [photo] = card.photos;
    if (photo) {
      return { photo, card };
    }
  }
  return null;
}

/**
 * The newest bags, every model before any model's second (cards.ts). The bag at the top of the page is left
 * out where there are others enough, since the page would show it twice.
 */
export function newestFor(cards: readonly BagCard[], top: BagCard | null): BagCard[] {
  return cardsForHome(cards.length > homeCards ? cards.filter((card) => card !== top) : cards, homeCards);
}

/**
 * The photos of a group's wide frame, side by side: its two newest bags', of two models where it has them,
 * since one bag's tall photo in a wide frame loses its strap and its foot. Not the bag at the top of the page
 * while the group has two others; one photo for a group of one bag, none for one with no photo.
 */
export function pairFor(cards: readonly BagCard[], group: StoreTag, top: BagCard | null): StorePhoto[] {
  const candidates = cards.filter((card) => card.group?.number === group.number && card.photos.length > 0);
  const others = candidates.filter((card) => card !== top);
  return cardsForHome(others.length > 1 ? others : candidates, 2).flatMap((card) => card.photos.slice(0, 1));
}

/** A print and the bag whose photo shows its cloth. */
export interface PrintCloth {
  print: StoreTag;
  photo: StorePhoto;
}

/**
 * The prints of the most bags first, each with the photo of a bag that has it: the one with the fewest other
 * prints, which shows this one best, then the newest, and one photo for two prints only where they have no
 * other. A print no bag's photo shows is left out.
 */
export function printsForHome(catalog: StoreCatalog, cards: readonly BagCard[]): PrintCloth[] {
  const taken = new Set<BagCard>();
  return catalog.prints
    .map((print) => ({
      print,
      bags: cards.filter((card) => card.photos.length > 0 && card.prints.some((each) => each.number === print.number)),
    }))
    .sort((a, b) => b.bags.length - a.bags.length)
    .slice(0, homePrints)
    .flatMap(({ print, bags }) => {
      const clearest = [...bags].sort((a, b) => a.prints.length - b.prints.length);
      const card = clearest.find((each) => !taken.has(each)) ?? clearest[0];
      const photo = card?.photos[0];
      if (!card || !photo) {
        return [];
      }
      taken.add(card);
      return [{ print, photo }];
    });
}
