import type { BagCard } from './cards';
import type { StoreBag, StorePattern, StoreSize } from './catalog';
import { first, type AddressQuery } from './choice';
import { patternKey, sizeKey } from '../shell/links';

// A bag's page (ADR 0066): which of the model's bags its address names, and in which size. Both are
// chosen by links and live in the address alone, as the list's filters do (ADR 0064 point 1): the bag by
// its number in the model, the size by its place among the model's sizes, since every bag of a model is
// made in each of them (task 11.4i).

/** A size of the model, and its place among them, from 1: the address's `s`. */
export interface ChosenSize {
  option: StoreSize;
  place: number;
}

/** One bag of a model, in one of the model's sizes when it has sizes. */
export interface ChosenBag {
  pattern: StorePattern;
  size: ChosenSize | null;
}

/**
 * The bag an address names. A card of the list names a bag, which opens in the model's first size. No
 * number, or one the model has not (a mistyped address, a bag whose photos were all taken off since the
 * link was sent), opens the model's first bag, and a size it has not its first size, rather than an error.
 */
export function chosenBag(bag: StoreBag, query: AddressQuery): ChosenBag | null {
  const asked = first(query[patternKey]);
  const pattern = bag.patterns.find((each) => String(each.key) === asked) ?? bag.patterns[0];
  if (!pattern) {
    return null;
  }
  const asks = Number(first(query[sizeKey]) || 1);
  const place = Number.isInteger(asks) && bag.sizes[asks - 1] ? asks : 1;
  const option = bag.sizes[place - 1];
  return { pattern, size: option ? { option, place } : null };
}

/**
 * Other bags to see after this one, one card per model: the models of its group first, then the rest.
 * In the catalog's order from the one after it, going round, not always the newest, so every model is
 * shown beside some other and an older one is still met.
 */
export function cardsBeside(cards: readonly BagCard[], number: number, limit: number): BagCard[] {
  const models = cards.filter((card, place) => cards.findIndex((each) => each.number === card.number) === place);
  const here = models.findIndex((card) => card.number === number);
  const group = models[here]?.group;
  const others = [...models.slice(here + 1), ...models.slice(0, Math.max(here, 0))];
  const alike = (card: BagCard) => group != null && card.group?.number === group.number;
  return [...others.filter(alike), ...others.filter((card) => !alike(card))].slice(0, limit);
}
