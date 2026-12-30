import { describe, expect, it } from 'vitest';
import { addressOf, bagsPath, leadsHere, links, listQueryIn, numberNamed } from '../shell/links';
import { messagesFor } from '../i18n/messages';
import { cardsForHome, cardsOf } from './cards';
import type { ColourCode, StoreCatalog, StoreGroup, StoreOption, StoreTag } from './catalog';
import {
  canonicalQuery,
  cardsIn,
  cardsPerPage,
  choiceIn,
  coloursToChoose,
  fewestOfASubject,
  groupsToChoose,
  inOrder,
  offersOrder,
  pageIn,
  printsToChoose,
  queryOf,
  relOf,
  subjectLists,
  subjectOf,
  withColour,
  withGroup,
  withOrder,
  withPrint,
  withoutFilters,
  withoutSearch,
} from './choice';
import { listDescription, listTitle, titleParts } from './titles';

const option = (id: string, text: string): StoreOption => ({ id, name: { text, lang: 'fa' } });

const tag = (number: number, word: string | null, text: string): StoreTag => ({
  number,
  word,
  name: { text, lang: 'fa' },
});

const hand: StoreGroup = { ...tag(1, 'hand', 'کیف دستی'), photo: null };
// No English name yet, so its address has its number alone.
const backpack: StoreGroup = { ...tag(2, null, 'کوله‌پشتی'), photo: null };
const suede = option('suede', 'جیر');
const linen = option('linen', 'کتان');
const navy: ColourCode = 'navy';
const red: ColourCode = 'red';
const cream: ColourCode = 'cream';

const bag = (
  number: number,
  groupNumber: number | null,
  patterns: [fabric: string | null, ...ColourCode[]][],
  price: number | null = null,
) => ({
  number,
  name: { text: `مدل ${number}`, lang: 'fa' as const },
  groupNumber,
  price,
  patterns: patterns.map(([fabricId, ...colours], index) => ({
    key: index + 1,
    fabricId,
    printNumbers: [],
    colours,
    isSoldOut: false,
    photos: [],
  })),
});

const catalog: StoreCatalog = {
  page: { top: null, cutting: null, sewing: null, checking: null },
  notes: { care: null, delivery: null, returns: null },
  post: null,
  groups: [hand, backpack],
  fabrics: [suede, linen],
  prints: [],
  // In the thirteen's own order, as the API lists them (ADR 0069), not the alphabet's.
  colours: [cream, red, navy],
  bags: [
    bag(103, 2, [
      ['linen', cream],
      ['linen', navy, cream],
    ]),
    bag(102, null, [['suede', navy]]),
    bag(101, 1, [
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
            { key: 1, fabricId: 'linen', printNumbers: [], colours: [navy], isSoldOut: false, photos: [main, second] },
            { key: 2, fabricId: 'linen', printNumbers: [], colours: [red], isSoldOut: true, photos: [] },
            { key: 3, fabricId: 'suede', printNumbers: [], colours: [navy], isSoldOut: false, photos: [other] },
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
    const choice = choiceIn({ group: 'hand-1', colour: 'red,CREAM' }, catalog);
    expect(choice).toEqual({ search: '', group: hand, prints: [], colours: [cream, red], sort: null });
    expect(keys(cardsIn(cards, choice))).toEqual(['101-1', '101-2', '101-3']);
  });

  it('finds a bag by any of the colours guessed from its photo', () => {
    expect(keys(cardsIn(cards, choiceIn({ colour: 'cream' }, catalog)))).toEqual(['103-1', '103-2', '101-3']);
    expect(keys(cardsIn(cards, choiceIn({ colour: 'navy' }, catalog)))).toEqual(['103-2', '102-1']);
  });

  it('leaves out what the catalog does not have, and takes the first of a name given twice', () => {
    expect(choiceIn({ group: 'gone-9', colour: 'cream,<script>,,purple' }, catalog)).toEqual({
      search: '',
      group: null,
      prints: [],
      colours: [cream],
      sort: null,
    });
    expect(choiceIn({ group: ['hand-1', '2'], colour: undefined }, catalog)).toEqual({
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
    expect(names({ group: 'hand-1' })).toEqual(['cream', 'red']);
    // An old link's colour the group no longer has: still there to be taken off.
    expect(names({ group: 'hand-1', colour: 'navy' })).toEqual(['cream', 'red', 'navy']);
  });

  it('never leads to an empty list: another group keeps only the colours of its bags', () => {
    const choice = choiceIn({ colour: 'red,cream' }, catalog);
    expect(withGroup(cards, choice, backpack)).toEqual({ group: '2', prints: [], colours: ['cream'], page: 1 });
    expect(withGroup(cards, choice, null)).toEqual({
      group: undefined,
      prints: [],
      colours: ['cream', 'red'],
      page: 1,
    });
  });

  it('adds a colour and takes it off', () => {
    const choice = choiceIn({ group: 'hand-1', colour: 'cream' }, catalog);
    expect(withColour(catalog, choice, red)).toEqual({
      group: 'hand-1',
      prints: [],
      colours: ['cream', 'red'],
      page: 1,
    });
    expect(withColour(catalog, choice, cream)).toEqual({ group: 'hand-1', prints: [], colours: [], page: 1 });
  });

  it('is one page for search engines: its group’s, whatever the colours', () => {
    const group = choiceIn({ group: 'hand-1' }, catalog);
    expect(bagsPath(canonicalQuery(group, 2, 80))).toBe('/bags?group=hand-1&page=2');
    expect(bagsPath(canonicalQuery(choiceIn({ group: 'hand-1', colour: 'red' }, catalog), 2, 80))).toBe(
      '/bags?group=hand-1',
    );
  });
});

describe('the prints and the choice of them (task 11.5d)', () => {
  // Added to the workshop's list in this order. Bag 103-1 is both a kilim and floral; 101-2 has none said.
  const kilim = tag(1, 'kilim', 'گلیم');
  const leopard = tag(2, 'leopard', 'پلنگی');
  const floral = tag(3, null, 'گل‌دار');
  const said: Record<string, StoreTag[]> = {
    '103-1': [kilim, floral],
    '103-2': [kilim],
    '102-1': [leopard],
    '101-1': [kilim],
    '101-3': [leopard],
  };
  const printed: StoreCatalog = {
    ...catalog,
    prints: [kilim, leopard, floral],
    bags: catalog.bags.map((model) => ({
      ...model,
      patterns: model.patterns.map((each) => ({
        ...each,
        printNumbers: (said[`${model.number}-${each.key}`] ?? []).map((print) => print.number),
      })),
    })),
  };
  const printedCards = cardsOf(printed);
  const chosen = (query: Record<string, string>) => choiceIn(query, printed);
  const offered = (query: Record<string, string>, among = printedCards) =>
    printsToChoose(among, chosen(query), printed).map(addressOf);

  it('stand on each card, none where the workshop has said none', () => {
    expect(printedCards[0]?.prints).toEqual([kilim, floral]);
    expect(printedCards[4]?.prints).toEqual([]);
    // One switched off since the copy of a bag was made is on no card: the catalog no longer lists it.
    expect(cardsOf({ ...printed, prints: [floral] })[0]?.prints).toEqual([floral]);
  });

  it('are read from the address in one order, and what the store does not have is left out', () => {
    expect(chosen({ print: '3,kilim-1,gone,gone-9,<script>' }).prints).toEqual([kilim, floral]);
    expect(chosen({ print: '' }).prints).toEqual([]);
  });

  it('find a bag with any of them, together with its group and colour', () => {
    expect(keys(cardsIn(printedCards, chosen({ print: 'kilim-1' })))).toEqual(['103-1', '103-2', '101-1']);
    expect(keys(cardsIn(printedCards, chosen({ print: '3,leopard-2' })))).toEqual(['103-1', '102-1', '101-3']);
    expect(keys(cardsIn(printedCards, chosen({ print: 'kilim-1', group: 'hand-1', colour: 'red' })))).toEqual([
      '101-1',
    ]);
  });

  it('are offered as the group’s bags have them, and those chosen, whatever the colours', () => {
    expect(offered({})).toEqual(['kilim-1', 'leopard-2', '3']);
    expect(offered({ group: 'hand-1' })).toEqual(['kilim-1', 'leopard-2']);
    expect(offered({ group: 'hand-1', colour: 'red' })).toEqual(['kilim-1', 'leopard-2']);
    // An old link's print the group does not have: still there to be taken off.
    expect(offered({ group: 'hand-1', print: '3' })).toEqual(['kilim-1', 'leopard-2', '3']);
  });

  it('are not offered where choosing one changes nothing', () => {
    const [both, one] = printedCards.filter((card) => card.group?.number === 2);
    expect(offered({}, [one!])).toEqual([]);
    expect(offered({ print: 'kilim-1' }, [one!])).toEqual(['kilim-1']);
    // One print, but a bag without it: a choice, unlike a single colour.
    expect(offered({}, [one!, printedCards[4]!])).toEqual(['kilim-1']);
    expect(offered({}, [both!, one!])).toEqual(['kilim-1', '3']);
    expect(printsToChoose(cards, choiceIn({}, catalog), catalog)).toEqual([]);
  });

  it('never lead to an empty list: only the colours and prints there still are stay chosen', () => {
    const colours = (query: Record<string, string>) => coloursToChoose(printedCards, chosen(query), printed);
    expect(colours({ print: 'leopard-2' })).toEqual(['cream', 'navy']);
    const choice = chosen({ print: 'kilim-1,3', colour: 'red,cream' });
    // Taken off, added, and another group.
    expect(withPrint(printedCards, printed, choice, kilim)).toMatchObject({ prints: ['3'], colours: ['cream'] });
    expect(withPrint(printedCards, printed, choice, leopard)).toMatchObject({
      prints: ['kilim-1', 'leopard-2', '3'],
      colours: ['cream', 'red'],
    });
    expect(withGroup(printedCards, choice, hand)).toMatchObject({ prints: ['kilim-1'], colours: ['red'] });
  });

  it('stay in every other link, and go with the filters taken off', () => {
    const choice = chosen({ print: 'kilim-1', q: 'کیف', colour: 'cream' });
    expect(withColour(printed, choice, cream)).toMatchObject({ prints: ['kilim-1'], colours: [] });
    expect(withOrder(choice, 'cheap').prints).toEqual(['kilim-1']);
    expect(withoutSearch(choice).prints).toEqual(['kilim-1']);
    expect(queryOf(choice, 2).prints).toEqual(['kilim-1']);
    expect(withoutFilters(choice)).toMatchObject({ search: 'کیف', prints: [], colours: [] });
  });

  it('several, or with a group, are the same bags again for a search engine, and links it does not follow', () => {
    const choice = chosen({ group: 'hand-1', print: 'kilim-1,leopard-2' });
    expect(bagsPath(queryOf(choice, 2))).toBe('/bags?group=hand-1&print=kilim-1,leopard-2&page=2');
    expect(bagsPath(canonicalQuery(choice, 2, 80))).toBe('/bags?group=hand-1');
    expect(bagsPath(canonicalQuery(chosen({ print: 'kilim-1,leopard-2' }), 2, 80))).toBe('/bags');
    expect(relOf(queryOf(choice))).toBe('nofollow');
    expect(relOf(queryOf(chosen({ group: 'hand-1', print: 'kilim-1' })))).toBe('nofollow');
    expect(relOf(withPrint(printedCards, printed, chosen({ print: 'kilim-1' }), kilim))).toBeUndefined();
  });

  describe('one alone, or one colour, of every bag (task 11.6)', () => {
    const kilims = chosen({ print: 'kilim-1' });
    const creams = chosen({ colour: 'cream' });

    it('is what the list is of, and nothing else chosen is', () => {
      expect(subjectOf(kilims)).toEqual({ print: kilim });
      expect(subjectOf(creams)).toEqual({ colour: 'cream' });
      // The same bags in another order.
      expect(subjectOf({ ...kilims, sort: 'cheap' })).toEqual({ print: kilim });
      const others: Record<string, string>[] = [
        {},
        { group: 'hand-1' },
        { group: 'hand-1', print: 'kilim-1' },
        { print: 'kilim-1', colour: 'cream' },
        { print: 'kilim-1,leopard-2' },
        { print: 'kilim-1', q: 'کیف' },
      ];
      for (const query of others) {
        expect(subjectOf(chosen(query)), JSON.stringify(query)).toBeNull();
      }
    });

    it('names the list in each language, a colour with a capital in English', () => {
      const titles = (choice: typeof kilims) =>
        (['fa', 'ar', 'en'] as const).map((locale) => listTitle(choice, messagesFor(locale)));
      expect(titles(chosen({ print: 'leopard-2' }))).toEqual(['کیف پلنگی', 'حقائب پلنگی', 'پلنگی bags']);
      expect(titles(chosen({ colour: 'navy' }))).toEqual(['کیف سرمه‌ای', 'حقائب بلون كحلي', 'Navy bags']);
      expect(titles(chosen({ group: 'hand-1', print: 'kilim-1' }))).toEqual(['کیف دستی', 'کیف دستی', 'کیف دستی']);
      expect(titles(chosen({ print: 'kilim-1,leopard-2' }))[0]).toBe('همهٔ کیف‌ها');
      // A print typed small in English opens the title with a capital, in the heading as in the browser's tab.
      const small = { ...kilims, prints: [{ ...leopard, name: { text: 'leopard', lang: 'en' as const } }] };
      expect(listTitle(small, messagesFor('en'))).toBe('Leopard bags');
      expect(titleParts(small, messagesFor('en')).name).toEqual({ text: 'Leopard', lang: 'en' });
    });

    it('says nothing of Persian patterns of a print or a colour, as every bag’s and a group’s list do', () => {
      const described = (query: Record<string, string>) => listDescription(chosen(query), messagesFor('fa'));
      expect(described({ print: 'leopard-2' })).toBe('کیف پلنگی از یلفان: پارچه‌ای، دوخت کارگاه یلفان در همدان.');
      expect(described({ colour: 'navy' })).toMatch(/^کیف سرمه‌ای از یلفان: پارچه‌ای، دوخت/);
      expect(described({ group: 'hand-1' })).toMatch(/^کیف دستی از یلفان: پارچه‌ای، با نقش‌های ایرانی/);
      expect(described({})).toBe(messagesFor('fa').list.description);
    });

    it('is a page of its own to a search engine when it has a row of bags, each further page too', () => {
      expect(bagsPath(canonicalQuery(kilims, 1, fewestOfASubject))).toBe('/bags?print=kilim-1');
      expect(bagsPath(canonicalQuery(creams, 2, 80))).toBe('/bags?colour=cream&page=2');
      expect(bagsPath(canonicalQuery(kilims, 1, fewestOfASubject - 1))).toBe('/bags');
      // Ordered by price: the same list in the newest's order.
      expect(bagsPath(canonicalQuery({ ...kilims, sort: 'dear' }, 2, 80))).toBe('/bags?print=kilim-1');
      expect(relOf(queryOf(kilims))).toBeUndefined();
      expect(relOf(queryOf(creams, 2))).toBeUndefined();
      expect(relOf(queryOf({ ...kilims, sort: 'dear' }))).toBe('nofollow');
    });

    it('is in the sitemap then, and only then', () => {
      // Three kilims and three creams; a model of two more of each fills their row.
      expect(subjectLists(printed, printedCards)).toEqual([]);
      const more = bag(104, null, [
        ['linen', cream],
        ['linen', cream],
      ]);
      const fuller: StoreCatalog = {
        ...printed,
        bags: [{ ...more, patterns: more.patterns.map((each) => ({ ...each, printNumbers: [1] })) }, ...printed.bags],
      };
      expect(subjectLists(fuller, cardsOf(fuller)).map((list) => bagsPath(list))).toEqual([
        '/bags?print=kilim-1',
        '/bags?colour=cream',
      ]);
    });
  });
});

describe('a list’s address read back by the language switch', () => {
  it('holds what it was written with, several prints and colours apart', () => {
    const read = (query: string) => listQueryIn(new URLSearchParams(query));
    const list = {
      search: 'کیف سبز',
      group: 'hand-1',
      prints: ['kilim-1', 'leopard-2'],
      colours: ['cream'],
      sort: 'cheap',
    };
    expect(read(bagsPath({ ...list, page: 2 }).split('?')[1]!)).toEqual(list);
    expect(read('')).toEqual({ prints: [], colours: [] });
    // Two in one value are two: not a page of its own.
    expect(relOf(read('print=kilim-1,leopard-2'))).toBe('nofollow');
    expect(relOf(read('group=hand-1&colour=cream'))).toBe('nofollow');
    expect(relOf(read('print=kilim-1'))).toBeUndefined();
  });
});

describe('a link to a list', () => {
  it('is for a search engine to follow only when no colour is chosen in it beside a group or another', () => {
    const choice = choiceIn({ group: 'hand-1', colour: 'cream' }, catalog);
    expect(relOf(withColour(catalog, choice, red))).toBe('nofollow');
    expect(relOf(queryOf(choice, 2))).toBe('nofollow');
    // The group taken off: the colour's own list.
    expect(relOf(withGroup(cards, choice, null))).toBeUndefined();
    // The one colour taken off: the group's own list.
    expect(relOf(withColour(catalog, choice, cream))).toBeUndefined();
    expect(relOf(queryOf({ search: '', group: hand, prints: [], colours: [], sort: null }, 2))).toBeUndefined();
    expect(relOf({})).toBeUndefined();
  });
});

describe('a search in an address', () => {
  const choice = choiceIn({ q: ' كيف  سبز ', group: 'hand-1', colour: 'cream' }, catalog);

  it('is what was typed, on one line, beside the group and the colours', () => {
    expect(choice).toEqual({ search: 'كيف سبز', group: hand, prints: [], colours: [cream], sort: null });
    expect(choiceIn({ q: ['کوله', 'کیف'] }, catalog).search).toBe('کوله');
    expect(choiceIn({ q: '؟!' }, catalog).search).toBe('');
  });

  it('stays in every link of the list, and is taken off alone', () => {
    const search = 'كيف سبز';
    expect(withColour(catalog, choice, cream)).toEqual({ search, group: 'hand-1', prints: [], colours: [], page: 1 });
    expect(withGroup(cards, choice, null)).toEqual({
      search,
      group: undefined,
      prints: [],
      colours: ['cream'],
      page: 1,
    });
    expect(queryOf(choice, 2)).toEqual({ search, group: 'hand-1', prints: [], colours: ['cream'], page: 2 });
    expect(withoutFilters(choice)).toEqual({ search, group: undefined, prints: [], colours: [], page: 1 });
    expect(bagsPath(withoutSearch(choice))).toBe('/bags?group=hand-1&colour=cream');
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

describe('a group or a print in an address (ADR 0090)', () => {
  it('is its word and its number, or its number while it has no word', () => {
    expect(addressOf({ number: 12, word: 'shoulder-bags' })).toBe('shoulder-bags-12');
    expect(addressOf({ number: 3, word: null })).toBe('3');
    // A name that ends in a number of its own.
    expect(numberNamed(addressOf({ number: 7, word: 'size-40' }))).toBe(7);
  });

  it('is found by its number, whatever word stands before it', () => {
    expect(['shoulder-bags-12', 'totes-12', '12', '-12', 'کیف-12'].map(numberNamed)).toEqual([12, 12, 12, 12, 12]);
    for (const group of ['hand-1', 'old-name-1', '1']) {
      expect(choiceIn({ group, print: 'x-1' }, catalog)).toMatchObject({ group: hand, prints: [] });
    }
  });

  it('is none for an address that ends in no number, an id of before among them', () => {
    const none = [
      '',
      'hand',
      'hand1',
      '0',
      'hand-0',
      '01',
      '1-hand',
      '1.5',
      '1234567890',
      '0b9d5c1e-4a2f-4c3e-9b1a-2f6d8e0c7a11',
    ];
    expect(none.map(numberNamed)).toEqual(none.map(() => null));
  });

  it('points a search engine and every link at its word of today', () => {
    const old = choiceIn({ group: 'old-name-1', colour: 'cream' }, catalog);
    expect(bagsPath(canonicalQuery(old, 1, 80))).toBe('/bags?group=hand-1');
    expect(bagsPath(queryOf(old, 2))).toBe('/bags?group=hand-1&colour=cream&page=2');
  });
});

describe('the list’s addresses', () => {
  it('hold only what is chosen, and no number for the first page', () => {
    expect(links.bags('fa')).toBe('/fa/bags');
    expect(links.bags('en', { group: 'g-1', colours: ['a', 'b'], page: 1 })).toBe('/en/bags?group=g-1&colour=a,b');
    expect(links.bags('ar', { colours: [], page: 3 })).toBe('/ar/bags?page=3');
    expect(links.bag('fa', 101, 3)).toBe('/fa/bags/101?p=3');
    expect(bagsPath({ search: 'a&b=c کیف', group: 'g' })).toBe('/bags?q=a%26b%3Dc%20%DA%A9%DB%8C%D9%81&group=g');
  });

  it('know the page that is open by its path and its group, whatever else is chosen', () => {
    const open = new URLSearchParams('group=g-1&colour=a&page=2');
    expect(leadsHere('/fa/bags?group=g-1', '/fa/bags', open)).toBe(true);
    // From a link sent before the group had its name, or had another.
    expect(leadsHere('/fa/bags?group=shoulder-1', '/fa/bags', open)).toBe(true);
    expect(leadsHere('/fa/bags?group=g-2', '/fa/bags', open)).toBe(false);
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
      bag(105, 1, one, 29_000_000),
      bag(104, 1, one),
      bag(103, 2, [...one, ['suede', red]], 38_000_000),
      bag(102, 1, one, 29_000_000),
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
    const same = pricedCards.filter((card) => card.group?.number === 1);
    expect(offersOrder(same, { sort: null })).toBe(false);
    expect(offersOrder(same, { sort: 'cheap' })).toBe(true);
  });

  it('is kept by every other choice, and starts the list again from its first page', () => {
    const choice = choiceIn({ group: 'hand-1', colour: 'navy', q: 'کیف', sort: 'cheap' }, priced);
    expect(withColour(priced, choice, navy).sort).toBe('cheap');
    expect(withGroup(pricedCards, choice, null).sort).toBe('cheap');
    expect(withoutSearch(choice).sort).toBe('cheap');
    expect(withoutFilters(choice)).toMatchObject({ search: 'کیف', group: undefined, colours: [], sort: 'cheap' });
    expect(queryOf(choice, 2)).toMatchObject({ sort: 'cheap', page: 2 });
    expect(withOrder(choice, 'dear')).toMatchObject({ group: 'hand-1', colours: ['navy'], sort: 'dear', page: 1 });
    expect(withOrder(choice, null).sort).toBeUndefined();
  });

  it('is the same bags again for a search engine: its group’s list, and links it does not follow', () => {
    const choice = choiceIn({ group: 'hand-1', sort: 'cheap' }, priced);
    expect(bagsPath(canonicalQuery(choice, 2, 80))).toBe('/bags?group=hand-1');
    expect(relOf(queryOf(choice))).toBe('nofollow');
    expect(relOf(withOrder(choice, null))).toBeUndefined();
  });

  it('stands before the page in the address', () => {
    expect(bagsPath({ group: 'g', colours: ['navy'], sort: 'cheap', page: 2 })).toBe(
      '/bags?group=g&colour=navy&sort=cheap&page=2',
    );
  });
});
