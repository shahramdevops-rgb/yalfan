import { describe, expect, it } from 'vitest';
import { cardsOf, type BagCard } from './cards';
import type { StoreCatalog, StoreTag } from './catalog';
import { homeCards, newestFor, pairFor, printsForHome, topPhotoOf } from './home';

const tag = (number: number, word: string): StoreTag => ({ number, word, name: { text: word, lang: 'fa' } });
const [hand, backpack] = [tag(1, 'hand'), tag(2, 'backpack')];
const [kilim, floral, paisley] = [tag(1, 'kilim'), tag(2, 'floral'), tag(3, 'paisley')];
const photo = (id: string) => ({ id, width: 400, height: 500, widths: [360, 400] });

/** A model's bags, each by its prints and whether it has a photo, named `<model>-<key>`. */
const bag = (number: number, group: StoreTag | null, made: { prints?: StoreTag[]; bare?: true }[]) => ({
  number,
  name: { text: `مدل ${number}`, lang: 'fa' as const },
  groupNumber: group?.number ?? null,
  price: null,
  patterns: made.map(({ prints = [], bare }, index) => ({
    key: index + 1,
    fabricId: null,
    printNumbers: prints.map((print) => print.number),
    colours: [],
    isSoldOut: false,
    photos: bare ? [] : [photo(`${number}-${index + 1}`)],
  })),
});

const catalogOf = (bags: StoreCatalog['bags'], top: StoreCatalog['page']['top'] = null): StoreCatalog => ({
  page: { top, cutting: null, sewing: null, checking: null },
  notes: { care: null, delivery: null, returns: null },
  post: null,
  groups: [
    { ...hand, photo: null },
    { ...backpack, photo: null },
  ],
  fabrics: [],
  prints: [kilim, floral, paisley],
  colours: [],
  bags,
});

const idOf = (card: BagCard) => `${card.number}-${card.key}`;

describe('the first page’s own photo', () => {
  const bags = [bag(103, hand, [{ bare: true }, {}]), bag(102, hand, [{}])];

  it('is the workshop’s, which opens no bag, or the newest bag’s that has one', () => {
    const own = catalogOf(bags, photo('own'));
    expect(topPhotoOf(own, cardsOf(own))).toEqual({ photo: photo('own'), card: null });

    const none = catalogOf(bags);
    const top = topPhotoOf(none, cardsOf(none));
    expect(top?.photo.id).toBe('103-2');
    expect(top?.card && idOf(top.card)).toBe('103-2');
    expect(topPhotoOf(catalogOf([]), [])).toBeNull();
  });

  it('is not among the newest bags when there are more than the page holds', () => {
    const many = cardsOf(
      catalogOf([
        bag(
          103,
          hand,
          Array.from({ length: homeCards + 1 }, () => ({})),
        ),
      ]),
    );
    expect(newestFor(many, many[0]!).map(idOf)).toEqual(many.slice(1).map(idOf));
    const few = many.slice(0, homeCards);
    expect(newestFor(few, few[0]!)).toEqual(few);
    expect(newestFor(many, null)).toEqual(many.slice(0, homeCards));
  });
});

describe('a group’s photo', () => {
  const pair = (bags: StoreCatalog['bags'], top?: string) => {
    const cards = cardsOf(catalogOf(bags));
    return pairFor(cards, hand, cards.find((card) => idOf(card) === top) ?? null).map((each) => each.id);
  };

  it('is of its two newest bags, of two models where it has them', () => {
    expect(pair([bag(103, hand, [{}, {}]), bag(102, backpack, [{}]), bag(101, hand, [{}])])).toEqual([
      '103-1',
      '101-1',
    ]);
    expect(pair([bag(103, hand, [{}, {}, {}])])).toEqual(['103-1', '103-2']);
  });

  it('leaves out the bag at the top of the page while it has two others, and one with no photo always', () => {
    const three = [bag(103, hand, [{}]), bag(102, hand, [{}]), bag(101, hand, [{ bare: true }, {}])];
    expect(pair(three, '103-1')).toEqual(['102-1', '101-2']);
    expect(pair(three.slice(0, 2), '103-1')).toEqual(['103-1', '102-1']);
    expect(pair([bag(103, hand, [{}])], '103-1')).toEqual(['103-1']);
    expect(pair([bag(103, hand, [{ bare: true }])])).toEqual([]);
  });
});

describe('the prints of the first page', () => {
  const shown = (bags: StoreCatalog['bags']) => {
    const catalog = catalogOf(bags);
    return printsForHome(catalog, cardsOf(catalog)).map(({ print, photo: { id } }) => [print.word, id]);
  };

  it('are those of the most bags first, each on the bag that shows it best', () => {
    expect(
      shown([
        bag(103, null, [{ prints: [kilim, floral] }, { prints: [floral] }]),
        bag(102, null, [{ prints: [floral] }, { prints: [kilim] }]),
      ]),
    ).toEqual([
      ['floral', '103-2'],
      ['kilim', '102-2'],
    ]);
  });

  it('share a photo only where they have no other, and leave out a print no photo shows', () => {
    expect(shown([bag(103, null, [{ prints: [kilim, floral] }, { prints: [kilim, floral] }])])).toEqual([
      ['kilim', '103-1'],
      ['floral', '103-2'],
    ]);
    expect(shown([bag(103, null, [{ prints: [kilim, floral] }, { prints: [paisley], bare: true }])])).toEqual([
      ['kilim', '103-1'],
      ['floral', '103-1'],
    ]);
  });
});
