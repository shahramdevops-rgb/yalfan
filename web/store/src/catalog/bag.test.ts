import { describe, expect, it } from 'vitest';
import { messagesFor } from '../i18n/messages';
import { bagPath, links } from '../shell/links';
import { cardsBeside, chosenBag } from './bag';
import { patternText, type BagCard } from './cards';
import type { StoreBag, StoreOption, StoreSize, StoreTag } from './catalog';

const option = (id: string, text = id): StoreOption => ({ id, name: { text, lang: 'fa' } });
const linen = option('linen');
const small = { ...option('small'), measures: null };
const large = { ...option('large'), measures: null };

/** A model with the sizes given and bags by their numbers in it. */
const bag = (sizes: StoreSize[], keys: number[]): StoreBag => ({
  number: 101,
  name: { text: 'الوند', lang: 'fa' },
  description: null,
  group: null,
  price: null,
  measures: null,
  sizes,
  patterns: keys.map((key) => ({ key, fabric: linen, colours: ['navy'], isSoldOut: false, photos: [] })),
});

// Bag 2 had every photo taken off: its number is not given again (task 11.4i).
const sized = bag([small, large], [1, 3, 4]);
const plain = bag([], [1, 7]);

/** What an address opens, as «bag, size, its place». */
const opened = (model: StoreBag, p?: string | string[], s?: string | string[]) => {
  const chosen = chosenBag(model, { p, s });
  return chosen && [chosen.pattern.key, chosen.size?.option.id ?? null, chosen.size?.place ?? null];
};

describe('the bag an address names', () => {
  it('is a bag of the model in its first size, from a card of the list', () => {
    expect(opened(sized, '3')).toEqual([3, 'small', 1]);
    expect(opened(plain, '7')).toEqual([7, null, null]);
  });

  it('is in the size at the place the address names among the model’s, every bag being made in each', () => {
    expect(opened(sized, '4', '2')).toEqual([4, 'large', 2]);
    expect(opened(sized, '4', ['2', '1'])).toEqual([4, 'large', 2]);
  });

  it('is the model’s first bag when the address names none, or one the model has not', () => {
    for (const p of [undefined, '', '2', '99', '-1', '01', '3.0', '<script>']) {
      expect(opened(sized, p), String(p)).toEqual([1, 'small', 1]);
    }
    expect(opened(sized, ['4', '3'])).toEqual([4, 'small', 1]);
  });

  it('is in the first size when the address names one the model has not', () => {
    for (const s of ['', '0', '3', '-1', '1.5', 'large', '<script>']) {
      expect(opened(sized, '3', s), s).toEqual([3, 'small', 1]);
    }
    expect(opened(plain, '7', '2')).toEqual([7, null, null]);
  });

  it('is nothing for a model with no bag, which the API does not send', () => {
    expect(chosenBag(bag([], []), {})).toBeNull();
  });
});

describe('the bags beside a bag', () => {
  const tag = (number: number): StoreTag => ({ number, word: null, name: { text: String(number), lang: 'fa' } });
  const [hand, shoulder] = [tag(1), tag(2)];
  const card = (number: number, key: number, group: StoreTag | null): BagCard => ({
    number,
    key,
    group,
    name: { text: String(number), lang: 'fa' },
    fabric: linen,
    prints: [],
    colours: ['navy'],
    soldOut: false,
    price: null,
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
  it('is the model’s number, the bag’s in it when one is chosen, and the size’s place past the first', () => {
    expect([bagPath(101), bagPath(101, 3), bagPath(101, 3, 1), bagPath(101, 3, 2), links.bag('en', 101, 3, 2)]).toEqual(
      ['/bags/101', '/bags/101?p=3', '/bags/101?p=3', '/bags/101?p=3&s=2', '/en/bags/101?p=3&s=2'],
    );
  });

  it('says the colours after the cloth in Persian and Arabic, before it in English, in the page’s words', () => {
    const suede = option('f', 'جیر');
    expect(patternText({ fabric: suede, colours: ['brown'] }, 'fa', messagesFor('fa'))).toBe('جیر قهوه‌ای');
    expect(patternText({ fabric: suede, colours: ['navy', 'pink'] }, 'fa', messagesFor('fa'))).toBe(
      'جیر سرمه‌ای و صورتی',
    );
    expect(patternText({ fabric: suede, colours: ['brown'] }, 'ar', messagesFor('ar'))).toBe('جیر بني');
    const english = { fabric: option('f', 'suede'), colours: ['brown', 'cream'] as const };
    expect(patternText(english, 'en', messagesFor('en'))).toBe('Brown and cream suede');
  });

  it('is its fabric alone, its colours alone, or nothing, as the workshop and the photo have said', () => {
    expect(patternText({ fabric: option('f', 'جیر'), colours: [] }, 'fa', messagesFor('fa'))).toBe('جیر');
    expect(patternText({ fabric: null, colours: ['black', 'white', 'red'] }, 'fa', messagesFor('fa'))).toBe(
      'مشکی، سفید و قرمز',
    );
    expect(patternText({ fabric: null, colours: ['navy'] }, 'en', messagesFor('en'))).toBe('Navy');
    expect(patternText({ fabric: null, colours: [] }, 'fa', messagesFor('fa'))).toBe('');
  });
});
