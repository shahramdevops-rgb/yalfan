import { describe, expect, it } from 'vitest';
import type { StoreBag } from '../catalog/catalog';
import type { CartLine } from './cart';
import { shownLines, totalOf } from './lines';

const small = 'dc6e4f2d-7b5a-4d6f-8c4b-5a9e1f3d0b44';
const large = 'ed5f3a1c-8c6b-4e7a-9d5c-6b0f2a4e1c55';
const sizeNamed = (id: string, text: string) => ({ id, name: { text, lang: 'fa' as const }, measures: null });

/** A model with two bags, the second sold out. */
const bag = (number: number, price: number | null, sizes: StoreBag['sizes'] = []): StoreBag => ({
  number,
  name: { text: `مدل ${number}`, lang: 'fa' },
  description: null,
  group: null,
  price,
  measures: null,
  sizes,
  patterns: [
    { key: 1, fabric: null, colours: ['navy'], isSoldOut: false, photos: [] },
    { key: 2, fabric: null, colours: ['red'], isSoldOut: true, photos: [] },
  ],
});
const sized = bag(109, 38_000_000, [sizeNamed(small, 'کوچک'), sizeNamed(large, 'بزرگ')]);
const plain = bag(108, 29_000_000);
const unpriced = bag(107, null);
const line = (number: number, key: number, count = 1, size: string | null = null): CartLine => ({
  number,
  key,
  size,
  count,
});
const show = (...lines: CartLine[]) => shownLines(lines, [sized, plain, unpriced]);

describe('the lines of a cart, as the store has their bags today', () => {
  it('says what each costs and what all of them do', () => {
    const shown = show(line(109, 1, 2, large), line(108, 1));
    expect(shown.map(({ state, amount }) => [state, amount])).toEqual([
      ['ready', 76_000_000],
      ['ready', 29_000_000],
    ]);
    expect(totalOf(shown)).toBe(105_000_000);
    // The size by its place, for the bag's address.
    expect(shown[0]?.size).toEqual({ option: sized.sizes[1], place: 2 });
    expect(shown[1]?.size).toBeNull();
  });

  it('says why a bag cannot be bought now, and leaves it out of the total', () => {
    const shown = show(
      line(108, 2, 3), // sold out
      line(107, 1), // no price
      line(107, 2), // no price and sold out: the second is the reason
      line(109, 1), // sizes since it was put in
      line(109, 1, 1, '00000000-0000-4000-8000-000000000000'), // a size it has no more
      line(108, 1, 1, small), // no sizes any more
      line(108, 9), // a bag whose photos were all taken off
      line(999, 1), // a model taken off the store
      line(108, 1, 2),
    );
    expect(shown.map(({ state }) => state)).toEqual([
      'soldOut',
      'unpriced',
      'soldOut',
      'sizeGone',
      'sizeGone',
      'sizeGone',
      'gone',
      'gone',
      'ready',
    ]);
    expect(shown.filter(({ amount }) => amount !== null)).toHaveLength(1);
    expect(totalOf(shown)).toBe(58_000_000);
  });

  it('has no total when nothing in it can be bought', () => {
    expect(totalOf(show(line(108, 2)))).toBeNull();
    expect(totalOf([])).toBeNull();
  });
});
