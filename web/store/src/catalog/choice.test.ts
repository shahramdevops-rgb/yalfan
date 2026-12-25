import { describe, expect, it } from 'vitest';
import { bagsPath, leadsHere, links } from '../shell/links';
import { cardsForHome, cardsOf } from './cards';
import type { ColourCode, StoreCatalog, StoreGroup, StoreOption } from './catalog';
import {
  canonicalQuery,
  cardsIn,
  cardsPerPage,
  choiceIn,
  coloursToChoose,
  groupsToChoose,
  inOrder,
  offersOrder,
  pageIn,
  printsToChoose,
  queryOf,
  relOf,
  withColour,
  withGroup,
  withOrder,
  withPrint,
  withoutFilters,
  withoutSearch,
} from './choice';

const option = (id: string, text: string): StoreOption => ({ id, name: { text, lang: 'fa' } });

const hand: StoreGroup = { ...option('hand', 'کیف دستی'), photo: null };
const backpack: StoreGroup = { ...option('backpack', 'کوله‌پشتی'), photo: null };
const suede = option('suede', 'جیر');
const linen = option('linen', 'کتان');
const navy: ColourCode = 'navy';
const red: ColourCode = 'red';
const cream: ColourCode = 'cream';

const bag = (
  number: number,
  groupId: string | null,
  patterns: [fabric: string | null, ...ColourCode[]][],
  price: number | null = null,
) => ({
  number,
  name: { text: `مدل ${number}`, lang: 'fa' as const },
  groupId,
  price,
  patterns: patterns.map(([fabricId, ...colours], index) => ({
    key: index + 1,
    fabricId,
    printIds: [],
    colours,
    photos: [],
  })),
});

const catalog: StoreCatalog = {
  page: { top: null, cutting: null, sewing: null, checking: null },
  groups: [hand, backpack],
  fabrics: [suede, linen],
  prints: [],
  // In the thirteen's own order, as the API lists them (ADR 0069), not the alphabet's.
  colours: [cream, red, navy],
  bags: [
    bag(103, 'backpack', [
      ['linen', cream],
      ['linen', navy, cream],
    ]),
    bag(102, null, [['suede', navy]]),
    bag(101, 'hand', [
      ['suede', red],
      [null, red],
      ['suede', cream],
    ]),
  ],
};
const cards = cardsOf(catalog);
const keys = (list: readonly { number: number; key: number }[]) => list.map((card) => `${card.number}-${card.key}`);

describe('the cards', () => {
  it('are one per bag of a model, in the catalog’s order, each with its group, fabric and colours', () => {
    expect(keys(cards)).toEqual(['103-1', '103-2', '102-1', '101-1', '101-2', '101-3']);
    expect(cards[1]).toMatchObject({ group: backpack, fabric: linen, colours: [navy, cream] });
    expect(cards[2]).toMatchObject({ group: null, fabric: suede, colours: [navy] });
    // No fabric said by the workshop: the card names none (task 11.4i).
    expect(cards[4]).toMatchObject({ group: hand, fabric: null, colours: [red] });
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
            { key: 1, fabricId: 'linen', printIds: [], colours: [navy], photos: [main, second] },
            { key: 2, fabricId: 'linen', printIds: [], colours: [red], photos: [] },
            { key: 3, fabricId: 'suede', printIds: [], colours: [navy], photos: [other] },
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
    const choice = choiceIn({ group: 'hand', colour: 'red,CREAM' }, catalog);
    expect(choice).toEqual({ search: '', group: hand, prints: [], colours: [cream, red], sort: null });
    expect(keys(cardsIn(cards, choice))).toEqual(['101-1', '101-2', '101-3']);
  });

  it('finds a bag by any of the colours guessed from its photo', () => {
    expect(keys(cardsIn(cards, choiceIn({ colour: 'cream' }, catalog)))).toEqual(['103-1', '103-2', '101-3']);
    expect(keys(cardsIn(cards, choiceIn({ colour: 'navy' }, catalog)))).toEqual(['103-2', '102-1']);
  });

  it('leaves out what the catalog does not have, and takes the first of a name given twice', () => {
    expect(choiceIn({ group: 'gone', colour: 'cream,<script>,,purple' }, catalog)).toEqual({
      search: '',
      group: null,
      prints: [],
      colours: [cream],
      sort: null,
    });
    expect(choiceIn({ group: ['hand', 'backpack'], colour: undefined }, catalog)).toEqual({
      search: '',
      group: hand,
      prints: [],
      colours: [],
      sort: null,
    });
    expect(keys(cardsIn(cards, choiceIn({}, catalog)))).toEqual(keys(cards));
  });

  it('offers the colours of the group’s bags, and those chosen, in the thirteen’s own order', () => {
    const names = (query: Record<string, string>) => coloursToChoose(cards, choiceIn(query, catalog), catalog);
    expect(names({})).toEqual(['cream', 'red', 'navy']);
    expect(names({ group: 'hand' })).toEqual(['cream', 'red']);
    // An old link's colour the group no longer has: still there to be taken off.
    expect(names({ group: 'hand', colour: 'navy' })).toEqual(['cream', 'red', 'navy']);
  });

  it('never leads to an empty list: another group keeps only the colours of its bags', () => {
    const choice = choiceIn({ colour: 'red,cream' }, catalog);
    expect(withGroup(cards, choice, backpack)).toEqual({ group: 'backpack', prints: [], colours: ['cream'], page: 1 });
    expect(withGroup(cards, choice, null)).toEqual({
      group: undefined,
      prints: [],
      colours: ['cream', 'red'],
      page: 1,
    });
  });

  it('adds a colour and takes it off', () => {
    const choice = choiceIn({ group: 'hand', colour: 'cream' }, catalog);
    expect(withColour(catalog, choice, red)).toEqual({ group: 'hand', prints: [], colours: ['cream', 'red'], page: 1 });
    expect(withColour(catalog, choice, cream)).toEqual({ group: 'hand', prints: [], colours: [], page: 1 });
  });

  it('is one page for search engines: its group’s, whatever the colours', () => {
    const group = choiceIn({ group: 'hand' }, catalog);
    expect(bagsPath(canonicalQuery(group, 2))).toBe('/bags?group=hand&page=2');
    expect(bagsPath(canonicalQuery(choiceIn({ group: 'hand', colour: 'red' }, catalog), 2))).toBe('/bags?group=hand');
  });
});

describe('the prints and the choice of them (task 11.5d)', () => {
  // Added to the workshop's list in this order. Bag 103-1 is both a kilim and floral; 101-2 has none said.
  const kilim = option('kilim', 'گلیم');
  const leopard = option('leopard', 'پلنگی');
  const floral = option('floral', 'گل‌دار');
  const said: Record<string, string[]> = {
    '103-1': ['kilim', 'floral'],
    '103-2': ['kilim'],
    '102-1': ['leopard'],
    '101-1': ['kilim'],
    '101-3': ['leopard'],
  };
  const printed: StoreCatalog = {
    ...catalog,
    prints: [kilim, leopard, floral],
    bags: catalog.bags.map((model) => ({
      ...model,
      patterns: model.patterns.map((each) => ({ ...each, printIds: said[`${model.number}-${each.key}`] ?? [] })),
    })),
  };
  const printedCards = cardsOf(printed);
  const chosen = (query: Record<string, string>) => choiceIn(query, printed);
  const offered = (query: Record<string, string>, among = printedCards) =>
    printsToChoose(among, chosen(query), printed).map((print) => print.id);

  it('stand on each card, none where the workshop has said none', () => {
    expect(printedCards[0]?.prints).toEqual([kilim, floral]);
    expect(printedCards[4]?.prints).toEqual([]);
    // One switched off since the copy of a bag was made is on no card: the catalog no longer lists it.
    expect(cardsOf({ ...printed, prints: [floral] })[0]?.prints).toEqual([floral]);
  });

  it('are read from the address in one order, and what the store does not have is left out', () => {
    expect(chosen({ print: 'floral,KILIM,gone,<script>' }).prints).toEqual([kilim, floral]);
    expect(chosen({ print: '' }).prints).toEqual([]);
  });

  it('find a bag with any of them, together with its group and colour', () => {
    expect(keys(cardsIn(printedCards, chosen({ print: 'kilim' })))).toEqual(['103-1', '103-2', '101-1']);
    expect(keys(cardsIn(printedCards, chosen({ print: 'floral,leopard' })))).toEqual(['103-1', '102-1', '101-3']);
    expect(keys(cardsIn(printedCards, chosen({ print: 'kilim', group: 'hand', colour: 'red' })))).toEqual(['101-1']);
  });

  it('are offered as the group’s bags have them, and those chosen, whatever the colours', () => {
    expect(offered({})).toEqual(['kilim', 'leopard', 'floral']);
    expect(offered({ group: 'hand' })).toEqual(['kilim', 'leopard']);
    expect(offered({ group: 'hand', colour: 'red' })).toEqual(['kilim', 'leopard']);
    // An old link's print the group does not have: still there to be taken off.
    expect(offered({ group: 'hand', print: 'floral' })).toEqual(['kilim', 'leopard', 'floral']);
  });

  it('are not offered where choosing one changes nothing', () => {
    const [both, one] = printedCards.filter((card) => card.group?.id === 'backpack');
    expect(offered({}, [one!])).toEqual([]);
    expect(offered({ print: 'kilim' }, [one!])).toEqual(['kilim']);
    // One print, but a bag without it: a choice, unlike a single colour.
    expect(offered({}, [one!, printedCards[4]!])).toEqual(['kilim']);
    expect(offered({}, [both!, one!])).toEqual(['kilim', 'floral']);
    expect(printsToChoose(cards, choiceIn({}, catalog), catalog)).toEqual([]);
  });

  it('never lead to an empty list: only the colours and prints there still are stay chosen', () => {
    const colours = (query: Record<string, string>) => coloursToChoose(printedCards, chosen(query), printed);
    expect(colours({ print: 'leopard' })).toEqual(['cream', 'navy']);
    const choice = chosen({ print: 'kilim,floral', colour: 'red,cream' });
    // Taken off, added, and another group.
    expect(withPrint(printedCards, printed, choice, kilim)).toMatchObject({ prints: ['floral'], colours: ['cream'] });
    expect(withPrint(printedCards, printed, choice, leopard)).toMatchObject({
      prints: ['kilim', 'leopard', 'floral'],
      colours: ['cream', 'red'],
    });
    expect(withGroup(printedCards, choice, hand)).toMatchObject({ prints: ['kilim'], colours: ['red'] });
  });

  it('stay in every other link, and go with the filters taken off', () => {
    const choice = chosen({ print: 'kilim', q: 'کیف', colour: 'cream' });
    expect(withColour(printed, choice, cream)).toMatchObject({ prints: ['kilim'], colours: [] });
    expect(withOrder(choice, 'cheap').prints).toEqual(['kilim']);
    expect(withoutSearch(choice).prints).toEqual(['kilim']);
    expect(queryOf(choice, 2).prints).toEqual(['kilim']);
    expect(withoutFilters(choice)).toMatchObject({ search: 'کیف', prints: [], colours: [] });
  });

  it('are the same bags again for a search engine: the group’s list, and links it does not follow', () => {
    const choice = chosen({ group: 'hand', print: 'kilim,leopard' });
    expect(bagsPath(queryOf(choice, 2))).toBe('/bags?group=hand&print=kilim,leopard&page=2');
    expect(bagsPath(canonicalQuery(choice, 2))).toBe('/bags?group=hand');
    expect(relOf(queryOf(choice))).toBe('nofollow');
    expect(relOf(withPrint(printedCards, printed, chosen({ print: 'kilim' }), kilim))).toBeUndefined();
  });
});

describe('a link to a list', () => {
  it('is for a search engine to follow only when no colour is chosen in it', () => {
    const choice = choiceIn({ group: 'hand', colour: 'cream' }, catalog);
    expect(relOf(withColour(catalog, choice, red))).toBe('nofollow');
    expect(relOf(withGroup(cards, choice, null))).toBe('nofollow');
    expect(relOf(queryOf(choice, 2))).toBe('nofollow');
    // The one colour taken off: the group's own list.
    expect(relOf(withColour(catalog, choice, cream))).toBeUndefined();
    expect(relOf(queryOf({ search: '', group: hand, prints: [], colours: [], sort: null }, 2))).toBeUndefined();
    expect(relOf({})).toBeUndefined();
  });
});

describe('a search in an address', () => {
  const choice = choiceIn({ q: ' كيف  سبز ', group: 'hand', colour: 'cream' }, catalog);

  it('is what was typed, on one line, beside the group and the colours', () => {
    expect(choice).toEqual({ search: 'كيف سبز', group: hand, prints: [], colours: [cream], sort: null });
    expect(choiceIn({ q: ['کوله', 'کیف'] }, catalog).search).toBe('کوله');
    expect(choiceIn({ q: '؟!' }, catalog).search).toBe('');
  });

  it('stays in every link of the list, and is taken off alone', () => {
    const search = 'كيف سبز';
    expect(withColour(catalog, choice, cream)).toEqual({ search, group: 'hand', prints: [], colours: [], page: 1 });
    expect(withGroup(cards, choice, null)).toEqual({
      search,
      group: undefined,
      prints: [],
      colours: ['cream'],
      page: 1,
    });
    expect(queryOf(choice, 2)).toEqual({ search, group: 'hand', prints: [], colours: ['cream'], page: 2 });
    expect(withoutFilters(choice)).toEqual({ search, group: undefined, prints: [], colours: [], page: 1 });
    expect(bagsPath(withoutSearch(choice))).toBe('/bags?group=hand&colour=cream');
  });

  it('offers only the groups it found a bag in, and the one chosen', () => {
    const found = cards.filter((card) => card.group === backpack);
    expect(
      groupsToChoose(found, { search: 'کوله', group: null, prints: [], colours: [], sort: null }, catalog),
    ).toEqual([backpack]);
    expect(
      groupsToChoose(found, { search: 'کوله', group: hand, prints: [], colours: [], sort: null }, catalog),
    ).toEqual([hand, backpack]);
    expect(groupsToChoose(cards, { search: '', group: null, prints: [], colours: [], sort: null }, catalog)).toEqual([
      hand,
      backpack,
    ]);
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

describe('the prices and the order by them (task 11.5)', () => {
  // The newest first, two of one price, and one the workshop has not priced.
  const one: [string, ColourCode][] = [['linen', navy]];
  const priced: StoreCatalog = {
    ...catalog,
    bags: [
      bag(105, 'hand', one, 29_000_000),
      bag(104, 'hand', one),
      bag(103, 'backpack', [...one, ['suede', red]], 38_000_000),
      bag(102, 'hand', one, 29_000_000),
      bag(101, null, one, 19_500_000),
    ],
  };
  const pricedCards = cardsOf(priced);

  it('gives each card its model’s price, and says to ask for one not typed yet', () => {
    expect(pricedCards.map((card) => card.price)).toEqual([
      29_000_000,
      'ask',
      38_000_000,
      38_000_000,
      29_000_000,
      19_500_000,
    ]);
  });

  it('says nothing of prices where no bag has one, as in Arabic and English', () => {
    expect(new Set(cards.map((card) => card.price))).toEqual(new Set([null]));
    expect(choiceIn({ sort: 'cheap' }, catalog).sort).toBeNull();
    expect(offersOrder(cards, { sort: null })).toBe(false);
  });

  it('puts the cheapest or the dearest first, those of no price last either way, the newest first of one price', () => {
    expect(keys(inOrder(pricedCards, 'cheap'))).toEqual(['101-1', '105-1', '102-1', '103-1', '103-2', '104-1']);
    expect(keys(inOrder(pricedCards, 'dear'))).toEqual(['103-1', '103-2', '105-1', '102-1', '101-1', '104-1']);
    expect(keys(inOrder(pricedCards, null))).toEqual(keys(pricedCards));
  });

  it('is read from the address, and anything else is the newest first', () => {
    expect(choiceIn({ sort: 'dear' }, priced).sort).toBe('dear');
    for (const sort of ['', 'newest', 'DEAR', '<script>', undefined]) {
      expect(choiceIn({ sort }, priced).sort, String(sort)).toBeNull();
    }
  });

  it('is offered when two prices differ, or when one is chosen and can be taken off', () => {
    expect(offersOrder(pricedCards, { sort: null })).toBe(true);
    const same = pricedCards.filter((card) => card.group?.id === 'hand');
    expect(offersOrder(same, { sort: null })).toBe(false);
    expect(offersOrder(same, { sort: 'cheap' })).toBe(true);
  });

  it('is kept by every other choice, and starts the list again from its first page', () => {
    const choice = choiceIn({ group: 'hand', colour: 'navy', q: 'کیف', sort: 'cheap' }, priced);
    expect(withColour(priced, choice, navy).sort).toBe('cheap');
    expect(withGroup(pricedCards, choice, null).sort).toBe('cheap');
    expect(withoutSearch(choice).sort).toBe('cheap');
    expect(withoutFilters(choice)).toMatchObject({ search: 'کیف', group: undefined, colours: [], sort: 'cheap' });
    expect(queryOf(choice, 2)).toMatchObject({ sort: 'cheap', page: 2 });
    expect(withOrder(choice, 'dear')).toMatchObject({ group: 'hand', colours: ['navy'], sort: 'dear', page: 1 });
    expect(withOrder(choice, null).sort).toBeUndefined();
  });

  it('is the same bags again for a search engine: its group’s list, and links it does not follow', () => {
    const choice = choiceIn({ group: 'hand', sort: 'cheap' }, priced);
    expect(bagsPath(canonicalQuery(choice, 2))).toBe('/bags?group=hand');
    expect(relOf(queryOf(choice))).toBe('nofollow');
    expect(relOf(withOrder(choice, null))).toBeUndefined();
  });

  it('stands before the page in the address', () => {
    expect(bagsPath({ group: 'g', colours: ['navy'], sort: 'cheap', page: 2 })).toBe(
      '/bags?group=g&colour=navy&sort=cheap&page=2',
    );
  });
});
