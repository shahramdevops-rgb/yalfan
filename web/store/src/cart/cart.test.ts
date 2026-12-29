import { describe, expect, it } from 'vitest';
import {
  bagNamed,
  bagText,
  cartIn,
  cartText,
  countOf,
  mostBags,
  mostOfOne,
  piecesIn,
  sellsIn,
  withCount,
  without,
  withOneMore,
  type CartBag,
  type CartLine,
} from './cart';

const size = 'dc6e4f2d-7b5a-4d6f-8c4b-5a9e1f3d0b44';
const alvand: CartBag = { number: 109, key: 2, size };
const ganjnameh: CartBag = { number: 108, key: 1, size: null };
const both: CartLine[] = [
  { ...alvand, count: 1 },
  { ...ganjnameh, count: 2 },
];

describe('the cart in its cookie', () => {
  it('is written and read back the same, in letters a cookie takes as they are', () => {
    const text = cartText(both);
    expect(text).toBe(`109-2-${size}_1.108-1_2`);
    expect(encodeURIComponent(text)).toBe(text);
    expect(cartIn(text)).toEqual(both);
    expect(cartIn(undefined)).toEqual([]);
    expect(cartIn('')).toEqual([]);
  });

  it('leaves out what it cannot read, whoever wrote it, and keeps the rest', () => {
    const wrong = [
      'x',
      '0-1_1',
      '109_1',
      '109-0_1',
      '109-2_0',
      '109-2_-1',
      '109-2_100',
      '109-2_1e1',
      '109-2_',
      '109-2',
      '109-2-abc_1',
      '1234567890-1_1',
      '<script>_1',
      '۱۰۹-۲_1',
    ];
    expect(cartIn([...wrong, '108-1_2'].join('.'))).toEqual([{ ...ganjnameh, count: 2 }]);
    // Named twice, it is taken once.
    expect(cartIn('108-1_2.108-1_5')).toEqual([{ ...ganjnameh, count: 2 }]);
  });

  it('is never longer than a browser keeps, however long a cookie was sent', () => {
    const long = Array.from({ length: 500 }, (_, index) => ({
      number: 100_000_000 + index,
      key: 999_999_999,
      size,
      count: 99,
    }));
    const read = cartIn(cartText(long));
    expect(read).toHaveLength(mostBags);
    expect(cartText(read).length).toBeLessThan(4000);
  });
});

describe('a bag as a form names it', () => {
  it('is read back the same, and anything else is no bag', () => {
    expect(bagNamed(bagText(alvand))).toEqual(alvand);
    expect(bagNamed(bagText(ganjnameh))).toEqual(ganjnameh);
    for (const wrong of [
      null,
      undefined,
      109,
      '',
      '109',
      '109-2-',
      ' 109-2',
      '109-2\n',
      `109-2-${size.toUpperCase()}`,
    ]) {
      expect(bagNamed(wrong)).toBeNull();
    }
  });
});

describe('what a visitor does to it', () => {
  it('puts a new bag after the others, and one more of a bag it has in its place', () => {
    expect(withOneMore([], alvand)).toEqual([{ ...alvand, count: 1 }]);
    expect(withOneMore(both, alvand)).toEqual([
      { ...alvand, count: 2 },
      { ...ganjnameh, count: 2 },
    ]);
    // The same bag in another size is another line.
    expect(withOneMore(both, { ...alvand, size: null })).toHaveLength(3);
  });

  it('takes no other bag once full, but one more of one it has', () => {
    const full = Array.from({ length: mostBags }, (_, index) => ({
      number: 200 + index,
      key: 1,
      size: null,
      count: 1,
    }));
    expect(withOneMore(full, alvand)).toBeNull();
    expect(withOneMore(full, full[0]!)?.[0]?.count).toBe(2);
  });

  it('keeps a number between one and the most, whatever a form says, and never puts in a bag it has not', () => {
    const countAfter = (count: number) => countOf(withCount(both, ganjnameh, count), ganjnameh);
    expect(countAfter(5)).toBe(5);
    expect([0, -3, NaN, 0.5].map(countAfter)).toEqual([1, 1, 1, 1]);
    expect([100, 1e9, Infinity].map(countAfter)).toEqual([mostOfOne, mostOfOne, mostOfOne]);
    expect(withCount([], alvand, 5)).toEqual([]);
  });

  it('takes a bag out whole, that size of it alone', () => {
    expect(without(both, ganjnameh)).toEqual([both[0]]);
    expect(without(both, { ...alvand, size: null })).toEqual(both);
  });

  it('counts every piece for the header', () => {
    expect(piecesIn(both)).toBe(3);
    expect(piecesIn([])).toBe(0);
  });
});

it('is on the Persian pages alone', () => {
  expect((['fa', 'ar', 'en'] as const).filter(sellsIn)).toEqual(['fa']);
});
