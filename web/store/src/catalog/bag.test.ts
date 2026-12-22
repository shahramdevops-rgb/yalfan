import { describe, expect, it } from 'vitest';
import { bagPath, links } from '../shell/links';
import { cardsBeside, chosenBag, withPattern } from './bag';
import { patternText, type BagCard } from './cards';
import type { StoreBag, StoreOption } from './catalog';

const option = (id: string, text = id): StoreOption => ({ id, name: { text, lang: 'fa' } });
const linen = option('linen');
const navy = option('navy');
const small = option('small');
const large = option('large');

/** A model whose patterns are each made in the sizes given, by size and the bag's number. */
const bag = (sizes: StoreOption[], patterns: { key: number; sizes: [StoreOption, number][] }[]): StoreBag => ({
  number: 101,
  name: { text: 'الوند', lang: 'fa' },
  description: null,
  group: null,
  sizes,
  patterns: patterns.map((pattern) => ({
    key: pattern.key,
    fabric: linen,
    colour: navy,
    sizes: pattern.sizes.map(([size, key]) => ({ sizeId: size.id, key })),
    photos: [],
  })),
});

const sized = bag(
  [small, large],
  [
    {
      key: 1,
      sizes: [
        [small, 1],
        [large, 4],
      ],
    },
    {
      key: 2,
      sizes: [
        [small, 2],
        [large, 5],
      ],
    },
    // Its small bag, number 3, is switched off: the pattern keeps that number as its key.
    { key: 3, sizes: [[large, 6]] },
  ],
);
const plain = bag(
  [],
  [
    { key: 1, sizes: [] },
    { key: 7, sizes: [] },
  ],
);

/** What an address opens, as «pattern, size, the bag's number». */
const opened = (model: StoreBag, p?: string | string[]) => {
  const chosen = chosenBag(model, { p });
  return chosen && [chosen.pattern.key, chosen.size?.option.id ?? null, chosen.key];
};

describe('the bag an address names', () => {
  it('is a pattern in its first size, from a card of the list', () => {
    expect(opened(sized, '2')).toEqual([2, 'small', 2]);
    expect(opened(plain, '7')).toEqual([7, null, 7]);
  });

  it('is one bag, in its size, by that bag’s own number', () => {
    expect(opened(sized, '5')).toEqual([2, 'large', 5]);
  });

  it('is the first size still shown when the pattern’s own number is of a bag switched off', () => {
    expect(opened(sized, '3')).toEqual([3, 'large', 6]);
    expect(chosenBag(sized, { p: '3' })?.sizes).toEqual([{ option: large, key: 6 }]);
  });

  it('is the model’s first when the address names none, or one the model has not', () => {
    for (const p of [undefined, '', '99', '-1', '01', '2.0', '<script>']) {
      expect(opened(sized, p), String(p)).toEqual([1, 'small', 1]);
    }
    expect(opened(sized, ['5', '2'])).toEqual([2, 'large', 5]);
  });

  it('is nothing for a model with no pattern, which the API does not send', () => {
    expect(chosenBag(bag([], []), {})).toBeNull();
  });
});

describe('another pattern', () => {
  const to = (p: string, key: number) =>
    withPattern(
      sized,
      chosenBag(sized, { p })!,
      sized.patterns.find((pattern) => pattern.key === key)!,
    ).key;

  it('keeps the size chosen when it is made in it', () => {
    expect(to('4', 2)).toBe(5);
    expect(to('1', 2)).toBe(2);
  });

  it('opens in its first size when it is not', () => {
    expect(to('1', 3)).toBe(6);
  });

  it('of a model without sizes is its own one bag', () => {
    expect(withPattern(plain, chosenBag(plain, {})!, plain.patterns[1]!).key).toBe(7);
  });
});

describe('the bags beside a bag', () => {
  const hand = option('hand');
  const shoulder = option('shoulder');
  const card = (number: number, key: number, group: StoreOption | null): BagCard => ({
    number,
    key,
    group,
    name: { text: String(number), lang: 'fa' },
    fabric: linen,
    colour: navy,
    photos: [],
    cloths: [],
  });
  const cards = [
    card(106, 1, hand),
    card(106, 2, hand),
    card(105, 1, shoulder),
    card(104, 3, hand),
    card(104, 4, hand),
    card(103, 1, null),
    card(102, 1, hand),
    card(101, 1, null),
  ];
  const beside = (number: number, limit = 4) =>
    cardsBeside(cards, number, limit).map((each) => `${each.number}-${each.key}`);

  it('are one per model, its group first, from the one after it and round again', () => {
    expect(beside(104)).toEqual(['102-1', '106-1', '103-1', '101-1']);
    expect(beside(106, 10)).toEqual(['104-3', '102-1', '105-1', '103-1', '101-1']);
  });

  it('of a model in no group are the next ones, not the others in no group first', () => {
    expect(beside(103)).toEqual(['102-1', '101-1', '106-1', '105-1']);
  });

  it('are none in a store with one model', () => {
    expect(cardsBeside([card(101, 1, hand), card(101, 2, hand)], 101, 4)).toEqual([]);
  });
});

describe('a bag’s address and name', () => {
  it('is the model’s number, and the bag’s own when one is chosen', () => {
    expect([bagPath(101), bagPath(101, 3), links.bag('en', 101, 3)]).toEqual([
      '/bags/101',
      '/bags/101?p=3',
      '/en/bags/101?p=3',
    ]);
  });

  it('says the colour after the cloth in Persian and Arabic, before it in English', () => {
    const names = { fabric: option('f', 'جیر'), colour: option('c', 'قهوه‌ای') };
    expect(['fa', 'ar'].map((locale) => patternText(names, locale as 'fa' | 'ar'))).toEqual([
      'جیر قهوه‌ای',
      'جیر قهوه‌ای',
    ]);
    const english = { fabric: option('f', 'suede'), colour: option('c', 'Brown') };
    expect(patternText(english, 'en')).toBe('Brown suede');
  });
});
