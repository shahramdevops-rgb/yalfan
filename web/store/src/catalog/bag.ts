import type { BagCard } from './cards';
import type { StoreBag, StoreOption, StorePattern } from './catalog';
import { first, type AddressQuery } from './choice';
import { patternKey } from '../shell/links';

// A bag's page (ADR 0066): which of the model's bags its address names. The pattern and the size are
// chosen by links and live in the address alone, as the list's filters do (ADR 0064 point 1), in one
// number: the bag's own in its model (ADR 0060 point 11).

/** A size a pattern is made in, and that bag's own number in the model. */
export interface BagSize {
  option: StoreOption;
  key: number;
}

/** One bag of a model: a pattern, in one of its sizes when the model has sizes. */
export interface ChosenBag {
  pattern: StorePattern;
  /** The sizes this pattern is made in, in the model's order; none for a model without sizes. */
  sizes: BagSize[];
  size: BagSize | null;
  /** The bag's own number in the model, its code's second part. */
  key: number;
}

/** A pattern in the size asked for, or in its first when it is not made in that one. */
function inSize(bag: StoreBag, pattern: StorePattern, wanted: (size: BagSize) => boolean): ChosenBag {
  const sizes = bag.sizes.flatMap((option) => {
    const made = pattern.sizes.find((size) => size.sizeId === option.id);
    return made ? [{ option, key: made.key }] : [];
  });
  const size = sizes.find(wanted) ?? sizes[0] ?? null;
  return { pattern, sizes, size, key: size?.key ?? pattern.key };
}

/**
 * The bag an address names. A card of the list names a pattern, which opens in its first size; a size
 * chosen on the page names one bag. No number, or one the model has not (a mistyped address, a bag
 * switched off since the link was sent), opens the model's first pattern rather than an error.
 */
export function chosenBag(bag: StoreBag, query: AddressQuery): ChosenBag | null {
  const asked = first(query[patternKey]);
  const names = (key: number) => String(key) === asked;
  const pattern =
    bag.patterns.find((each) => names(each.key) || each.sizes.some((size) => names(size.key))) ?? bag.patterns[0];
  return pattern ? inSize(bag, pattern, (size) => names(size.key)) : null;
}

/** The bag another pattern's link leads to: in the size already chosen, when it is made in it. */
export function withPattern(bag: StoreBag, chosen: ChosenBag, pattern: StorePattern): ChosenBag {
  return inSize(bag, pattern, (size) => size.option.id === chosen.size?.option.id);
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
  const alike = (card: BagCard) => group != null && card.group?.id === group.id;
  return [...others.filter(alike), ...others.filter((card) => !alike(card))].slice(0, limit);
}
