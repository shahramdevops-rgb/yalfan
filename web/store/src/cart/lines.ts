import type { StoreBag, StorePattern, StoreSize } from '../catalog/catalog';
import type { CartLine } from './cart';

/** One size of a model and its place among them, from 1, for the bag's address. */
interface LineSize {
  option: StoreSize;
  place: number;
}

/**
 * What the store says today of a bag in the cart. `ready` alone can be bought and counts in the total; the others say
 * why not: sold out; with no price typed, or taken off it since; the size gone from the model, or the model given
 * sizes since; and the bag itself no longer in the store.
 */
export type LineState = 'ready' | 'soldOut' | 'unpriced' | 'sizeGone' | 'gone';

/** A line of the cart as it is shown: with nothing but its code when the store no longer has the bag. */
export interface ShownLine {
  line: CartLine;
  state: LineState;
  bag: StoreBag | null;
  pattern: StorePattern | null;
  size: LineSize | null;
  /** What this many cost, in Rial, when they can be bought. */
  amount: number | null;
}

/** The cart's lines as the store has their bags today; `bags` are the models it still shows. */
export function shownLines(lines: readonly CartLine[], bags: readonly StoreBag[]): ShownLine[] {
  return lines.map((line) => {
    const bag = bags.find((each) => each.number === line.number) ?? null;
    const pattern = bag?.patterns.find((each) => each.key === line.key) ?? null;
    if (!bag || !pattern) {
      return { line, state: 'gone', bag: null, pattern: null, size: null, amount: null };
    }
    const index = bag.sizes.findIndex((each) => each.id === line.size);
    const option = bag.sizes[index];
    const size = option ? { option, place: index + 1 } : null;
    const sizeGone = bag.sizes.length > 0 ? size === null : line.size !== null;
    const state = sizeGone ? 'sizeGone' : pattern.isSoldOut ? 'soldOut' : bag.price === null ? 'unpriced' : 'ready';
    return {
      line,
      state,
      bag,
      pattern,
      size,
      amount: state === 'ready' && bag.price !== null ? bag.price * line.count : null,
    };
  });
}

/** What the bags that can be bought cost together, in Rial, the shipping not in it; nothing when none can. */
export function totalOf(shown: readonly ShownLine[]): number | null {
  const amounts = shown.flatMap(({ amount }) => (amount === null ? [] : [amount]));
  return amounts.length === 0 ? null : amounts.reduce((sum, amount) => sum + amount, 0);
}
