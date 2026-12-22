import { describe, expect, it } from 'vitest';
import { bagsPath, leadsHere, links } from '../shell/links';
import { cardsForHome, cardsOf } from './cards';
import type { StoreCatalog, StoreOption } from './catalog';
import {
  canonicalQuery,
  cardsIn,
  cardsPerPage,
  choiceIn,
  coloursToChoose,
  groupsToChoose,
  pageIn,
  queryOf,
  relOf,
  withColour,
  withGroup,
  withoutFilters,
  withoutSearch,
} from './choice';

const option = (id: string, text: string): StoreOption => ({ id, name: { text, lang: 'fa' } });

const hand = option('hand', 'کیف دستی');
const backpack = option('backpack', 'کوله‌پشتی');
const suede = option('suede', 'جیر');
const linen = option('linen', 'کتان');
// In the order they were added, as the API lists them, not the alphabet's.
const navy = option('navy', 'سرمه‌ای');
const rust = option('rust', 'آجری');
const cream = option('cream', 'کرم');

const bag = (number: number, groupId: string | null, patterns: [fabric: string, colour: string][]) => ({
  number,
  name: { text: `مدل ${number}`, lang: 'fa' as const },
  groupId,
  patterns: patterns.map(([fabricId, colourId], index) => ({ key: index + 1, fabricId, colourId, photos: [] })),
});

const catalog: StoreCatalog = {
  groups: [hand, backpack],
  fabrics: [suede, linen],
  colours: [navy, rust, cream],
  bags: [
    bag(103, 'backpack', [
      ['linen', 'cream'],
      ['linen', 'navy'],
    ]),
    bag(102, null, [['suede', 'navy']]),
    bag(101, 'hand', [
      ['suede', 'rust'],
      ['linen', 'rust'],
      ['suede', 'cream'],
    ]),
  ],
};
const cards = cardsOf(catalog);
const keys = (list: readonly { number: number; key: number }[]) => list.map((card) => `${card.number}-${card.key}`);

describe('the cards', () => {
  it('are one per pattern, in the catalog’s order, each with its group, fabric and colour', () => {
    expect(keys(cards)).toEqual(['103-1', '103-2', '102-1', '101-1', '101-2', '101-3']);
    expect(cards[0]).toMatchObject({ group: backpack, fabric: linen, colour: cream });
    expect(cards[2]).toMatchObject({ group: null, fabric: suede, colour: navy });
  });

  it('carry their own photos and every cloth of their model, by its main photo or none', () => {
    const photo = (id: string) => ({ id, width: 400, height: 500, widths: [360, 400] });
    const [main, second, other] = [photo('a'), photo('b'), photo('c')];
    const withPhotos = cardsOf({
      ...catalog,
      bags: [
        {
          ...bag(104, null, []),
          patterns: [
            { key: 1, fabricId: 'linen', colourId: 'navy', photos: [main, second] },
            { key: 2, fabricId: 'linen', colourId: 'rust', photos: [] },
            { key: 3, fabricId: 'suede', colourId: 'navy', photos: [other] },
          ],
        },
      ],
    });
    expect(withPhotos.map((card) => card.photos)).toEqual([[main, second], [], [other]]);
    const cloths = [
      { key: 1, photo: main },
      { key: 2, photo: null },
      { key: 3, photo: other },
    ];
    expect(withPhotos.map((card) => card.cloths)).toEqual([cloths, cloths, cloths]);
  });

  it('show every model on the first page before any model’s second pattern', () => {
    expect(keys(cardsForHome(cards, 3))).toEqual(['103-1', '102-1', '101-1']);
    expect(keys(cardsForHome(cards, 4))).toEqual(['103-1', '103-2', '102-1', '101-1']);
    expect(keys(cardsForHome(cards, 20))).toEqual(keys(cards));
    expect(cardsForHome([], 20)).toEqual([]);
  });
});

describe('the choice in an address', () => {
  it('is the group and the colours the address names, in one order however it has them', () => {
    const choice = choiceIn({ group: 'hand', colour: 'cream,rust' }, catalog);
    expect(choice).toEqual({ search: '', group: hand, colours: [rust, cream] });
    expect(keys(cardsIn(cards, choice))).toEqual(['101-1', '101-2', '101-3']);
  });

  it('leaves out what the catalog does not have, and takes the first of a name given twice', () => {
    expect(choiceIn({ group: 'gone', colour: 'cream,<script>,,' }, catalog)).toEqual({
      search: '',
      group: null,
      colours: [cream],
    });
    expect(choiceIn({ group: ['hand', 'backpack'], colour: undefined }, catalog)).toEqual({
      search: '',
      group: hand,
      colours: [],
    });
    expect(keys(cardsIn(cards, choiceIn({}, catalog)))).toEqual(keys(cards));
  });

  it('offers the colours the group is made in, and those chosen, by the alphabet', () => {
    const names = (query: Record<string, string>) =>
      coloursToChoose(cards, choiceIn(query, catalog), 'fa').map((colour) => colour.id);
    expect(names({})).toEqual(['rust', 'navy', 'cream']);
    expect(names({ group: 'backpack' })).toEqual(['navy', 'cream']);
    // An old link's colour the group no longer has: still there to be taken off.
    expect(names({ group: 'backpack', colour: 'rust' })).toEqual(['rust', 'navy', 'cream']);
  });

  it('never leads to an empty list: another group keeps only the colours it is made in', () => {
    const choice = choiceIn({ colour: 'rust,cream' }, catalog);
    expect(withGroup(cards, choice, backpack)).toEqual({ group: 'backpack', colours: ['cream'], page: 1 });
    expect(withGroup(cards, choice, null)).toEqual({ group: undefined, colours: ['rust', 'cream'], page: 1 });
  });

  it('adds a colour and takes it off', () => {
    const choice = choiceIn({ group: 'hand', colour: 'cream' }, catalog);
    expect(withColour(catalog, choice, rust)).toEqual({ group: 'hand', colours: ['rust', 'cream'], page: 1 });
    expect(withColour(catalog, choice, cream)).toEqual({ group: 'hand', colours: [], page: 1 });
  });

  it('is one page for search engines: its group’s, whatever the colours', () => {
    const group = choiceIn({ group: 'hand' }, catalog);
    expect(bagsPath(canonicalQuery(group, 2))).toBe('/bags?group=hand&page=2');
    expect(bagsPath(canonicalQuery(choiceIn({ group: 'hand', colour: 'rust' }, catalog), 2))).toBe('/bags?group=hand');
  });
});

describe('a link to a list', () => {
  it('is for a search engine to follow only when no colour is chosen in it', () => {
    const choice = choiceIn({ group: 'hand', colour: 'cream' }, catalog);
    expect(relOf(withColour(catalog, choice, rust))).toBe('nofollow');
    expect(relOf(withGroup(cards, choice, null))).toBe('nofollow');
    expect(relOf(queryOf(choice, 2))).toBe('nofollow');
    // The one colour taken off: the group's own list.
    expect(relOf(withColour(catalog, choice, cream))).toBeUndefined();
    expect(relOf(queryOf({ search: '', group: hand, colours: [] }, 2))).toBeUndefined();
    expect(relOf({})).toBeUndefined();
  });
});

describe('a search in an address', () => {
  const choice = choiceIn({ q: ' كيف  سبز ', group: 'hand', colour: 'cream' }, catalog);

  it('is what was typed, on one line, beside the group and the colours', () => {
    expect(choice).toEqual({ search: 'كيف سبز', group: hand, colours: [cream] });
    expect(choiceIn({ q: ['کوله', 'کیف'] }, catalog).search).toBe('کوله');
    expect(choiceIn({ q: '؟!' }, catalog).search).toBe('');
  });

  it('stays in every link of the list, and is taken off alone', () => {
    const search = 'كيف سبز';
    expect(withColour(catalog, choice, cream)).toEqual({ search, group: 'hand', colours: [], page: 1 });
    expect(withGroup(cards, choice, null)).toEqual({ search, group: undefined, colours: ['cream'], page: 1 });
    expect(queryOf(choice, 2)).toEqual({ search, group: 'hand', colours: ['cream'], page: 2 });
    expect(withoutFilters(choice)).toEqual({ search, group: undefined, colours: [], page: 1 });
    expect(bagsPath(withoutSearch(choice))).toBe('/bags?group=hand&colour=cream');
  });

  it('offers only the groups it found a bag in, and the one chosen', () => {
    const found = cards.filter((card) => card.group === backpack);
    expect(groupsToChoose(found, { search: 'کوله', group: null, colours: [] }, catalog)).toEqual([backpack]);
    expect(groupsToChoose(found, { search: 'کوله', group: hand, colours: [] }, catalog)).toEqual([hand, backpack]);
    expect(groupsToChoose(cards, { search: '', group: null, colours: [] }, catalog)).toEqual([hand, backpack]);
  });

  it('is never for a search engine to follow, whatever else the link holds', () => {
    expect(relOf(withoutFilters(choice))).toBe('nofollow');
    expect(relOf(withoutSearch({ ...choice, colours: [] }))).toBeUndefined();
  });
});

describe('the pages of the list', () => {
  const many = Array.from({ length: cardsPerPage * 2 + 1 }, (_, index) => ({ ...cards[0]!, key: index + 1 }));

  it('hold forty cards each, the last what is left', () => {
    expect(pageIn({}, many)).toMatchObject({ page: 1, pages: 3 });
    expect(pageIn({}, many).shown).toHaveLength(40);
    expect(pageIn({ page: '3' }, many).shown).toHaveLength(1);
  });

  it('open the nearest there is for a number that is none of them', () => {
    expect(['0', '-1', 'x', '1.5', '', '99999999'].map((page) => pageIn({ page }, many).page)).toEqual([
      1, 1, 1, 1, 1, 1,
    ]);
    expect(pageIn({ page: '99' }, many).page).toBe(3);
    expect(pageIn({ page: '2' }, [])).toEqual({ shown: [], page: 1, pages: 1 });
  });
});

describe('the list’s addresses', () => {
  it('hold only what is chosen, and no number for the first page', () => {
    expect(links.bags('fa')).toBe('/fa/bags');
    expect(links.bags('en', { group: 'g', colours: ['a', 'b'], page: 1 })).toBe('/en/bags?group=g&colour=a,b');
    expect(links.bags('ar', { colours: [], page: 3 })).toBe('/ar/bags?page=3');
    expect(links.bag('fa', 101, 3)).toBe('/fa/bags/101?p=3');
    expect(bagsPath({ search: 'a&b=c کیف', group: 'g' })).toBe('/bags?q=a%26b%3Dc%20%DA%A9%DB%8C%D9%81&group=g');
  });

  it('know the page that is open by its path and its group, whatever else is chosen', () => {
    const open = new URLSearchParams('group=g&colour=a&page=2');
    expect(leadsHere('/fa/bags?group=g', '/fa/bags', open)).toBe(true);
    expect(leadsHere('/fa/bags?group=h', '/fa/bags', open)).toBe(false);
    expect(leadsHere('/fa/bags', '/fa/bags', open)).toBe(false);
    expect(leadsHere('/fa/bags', '/fa/bags', new URLSearchParams('colour=a'))).toBe(true);
    expect(leadsHere('/fa/story', '/fa/bags', new URLSearchParams())).toBe(false);
  });
});
