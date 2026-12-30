import { describe, expect, it } from 'vitest';
import { locales } from '../i18n/locales';
import { messagesFor } from '../i18n/messages';
import { cardsOf } from './cards';
import type { ColourCode, StoreCatalog, StoreOption, StoreTag } from './catalog';
import { cardsFound, longestSearch, searchText, searchWords, wordsOf } from './search';

type Names = { fa: string; ar?: string; en?: string };

const groups = {
  hand: { fa: 'کیف دستی', ar: 'حقائب اليد', en: 'Handbags' },
  backpack: { fa: 'کوله‌پشتی', ar: 'حقائب الظهر' },
};
const fabrics = { suede: { fa: 'جیر', ar: 'شمواه', en: 'suede' }, kilim: { fa: 'گلیم', ar: 'كليم', en: 'kilim' } };
const prints = { leopard: { fa: 'پلنگی', ar: 'نقشة الفهد', en: 'Leopard' }, floral: { fa: 'گل‌دار' } };
/** What the workshop has said is drawn on a bag's cloth (ADR 0085), by the bag; of most, nothing. */
const said: Record<string, (keyof typeof prints)[]> = { '102-2': ['leopard'], '103-1': ['floral', 'leopard'] };
// A bag's colours are named by the store's own words in each language (ADR 0069).
const models: {
  number: number;
  names: Names;
  group: string | null;
  made: [fabric: string | null, ...ColourCode[]][];
}[] = [
  { number: 103, names: { fa: 'گلابی' }, group: 'hand', made: [['suede', 'green']] },
  {
    number: 102,
    names: { fa: 'بوعلی', ar: 'بو علي', en: 'Bu Ali' },
    group: 'backpack',
    made: [
      ['suede', 'green'],
      ['suede', 'navy'],
    ],
  },
  {
    number: 101,
    names: { fa: 'الوند', ar: 'ألوند', en: 'Alvand' },
    group: null,
    made: [
      ['kilim', 'blue', 'cream'],
      [null, 'green'],
    ],
  },
];

/** The number a group or a print has in the lists above, as the workshop added them. */
const numberIn = (list: Record<string, Names>, name: string) => Object.keys(list).indexOf(name) + 1;

/** The catalog as the API answers it in a language: a name not typed in it yet is the Persian one. */
const catalogs = locales.map((locale): StoreCatalog => {
  const text = (names: Names) => ({
    text: names[locale] ?? names.fa,
    lang: names[locale] === undefined ? ('fa' as const) : locale,
  });
  const options = (list: Record<string, Names>): StoreOption[] =>
    Object.entries(list).map(([id, names]) => ({ id, name: text(names) }));
  // Numbered from 1 in each list, so a group and a print have one number, as they do in the store.
  const tags = (list: Record<string, Names>): StoreTag[] =>
    Object.values(list).map((names, index) => ({ number: index + 1, word: null, name: text(names) }));
  return {
    page: { top: null, cutting: null, sewing: null, checking: null },
    notes: { care: null, delivery: null, returns: null },
    post: null,
    groups: tags(groups).map((group) => ({ ...group, photo: null })),
    fabrics: options(fabrics),
    prints: tags(prints),
    colours: ['cream', 'green', 'blue', 'navy'],
    bags: models.map(({ number, names, group, made }) => ({
      number,
      name: text(names),
      groupNumber: group === null ? null : numberIn(groups, group),
      price: null,
      patterns: made.map(([fabricId, ...colours], index) => ({
        key: index + 1,
        fabricId,
        printNumbers: (said[`${number}-${index + 1}`] ?? []).map((print) => numberIn(prints, print)),
        colours,
        isSoldOut: false,
        photos: [],
      })),
    })),
  };
});
const words = searchWords(locales.map((locale) => messagesFor(locale)));

/** What a search finds, as «model-bag». */
const found = (search: string, among = catalogs, languages = words) =>
  cardsFound(cardsOf(catalogs[0]!), search, { catalogs: among, ...languages }).map(
    (card) => `${card.number}-${card.key}`,
  );

const backpacks = ['102-1', '102-2'];
const greens = ['103-1', '102-1', '101-2'];
const every = ['103-1', '102-1', '102-2', '101-1', '101-2'];

describe('the search', () => {
  it('finds a bag by its model, its group, its fabric and any of its colours', () => {
    expect(found('الوند')).toEqual(['101-1', '101-2']);
    expect(found('کوله')).toEqual(backpacks);
    // Bag 2 of the model has no fabric said.
    expect(found('گلیم')).toEqual(['101-1']);
    expect(found('سبز')).toEqual(greens);
    expect(found('کرم')).toEqual(['101-1']);
    expect(found('آبی کرم')).toEqual(['101-1']);
  });

  it('finds a bag by any of its prints, in the three languages and beside its other names', () => {
    for (const word of [
      'پلنگی',
      'پلنگ',
      'طرح پلنگی',
      'نقش پلنگی',
      'الفهد',
      'فهد',
      'نقشة الفهد',
      'leopard',
      'Leopard print',
    ]) {
      expect(found(word), word).toEqual(['103-1', '102-2']);
    }
    expect(found('کوله پلنگی')).toEqual(['102-2']);
    expect(found('leopard green')).toEqual(['103-1']);
    for (const word of ['گل‌دار', 'گل دار', 'گلدار']) {
      expect(found(word), word).toEqual(['103-1']);
    }
    // The word alone is true of every bag, as «پارچه» is.
    expect(found('طرح')).toEqual(every);
  });

  it('finds a colour by its other names, in each language', () => {
    for (const word of ['سورمه‌ای', 'سرمه ای', 'كحلي', 'navy']) {
      expect(found(word), word).toEqual(['102-2']);
    }
    for (const word of ['بژ', 'شیری', 'بيج', 'beige', 'ivory', 'Cream', 'كريمي']) {
      expect(found(word), word).toEqual(['101-1']);
    }
  });

  it('asks for every word, in any order and whatever it names', () => {
    expect(found('کوله سبز')).toEqual(['102-1']);
    expect(found('سبز جیر بوعلی')).toEqual(['102-1']);
    expect(found('کوله آبی')).toEqual([]);
  });

  it('finds the same in any of the store’s languages', () => {
    for (const word of ['سبز', 'أخضر', 'green', 'GREEN', 'gree']) {
      expect(found(word), word).toEqual(greens);
    }
    expect(found('alvand سبز')).toEqual(['101-2']);
    // A model with no English name yet is found by its Persian one among English words.
    expect(found('green گلابی')).toEqual(['103-1']);
  });

  it('takes a name the same whichever keyboard typed it', () => {
    // The Arabic kaf and yeh, with and without the hamza, the marks and the tatweel.
    for (const word of ['کوله', 'كوله', 'كولة', 'کولهٔ', 'کولۀ', 'كـوله']) {
      expect(found(word), word).toEqual(backpacks);
    }
    expect(found('بوعلي')).toEqual(backpacks);
    expect(found('ابی')).toEqual(['101-1']);
    expect(found('الوند')).toEqual(found('ألوند'));
  });

  it('takes words written apart, together or with a half-space as the same', () => {
    for (const words of ['کوله‌پشتی', 'کوله پشتی', 'کولهپشتی', 'پشتی', 'کوله‌پشت', 'کوله-پشتی']) {
      expect(found(words), words).toEqual(backpacks);
    }
    for (const words of ['سرمه‌ای', 'سرمه ای', 'سرمهای', 'سرمه‌اي']) {
      expect(found(words), words).toEqual(['102-2']);
    }
    for (const words of ['bu ali', 'buali', 'Bu-Ali']) {
      expect(found(words), words).toEqual(backpacks);
    }
  });

  it('looks from the start of a word, not inside one', () => {
    // «آبی» is in «گلابی» too, and so is «لابی».
    expect(found('آبی')).toEqual(['101-1']);
    expect(found('لابی')).toEqual([]);
  });

  it('finds an Arabic word with its article and without it', () => {
    for (const word of ['الظهر', 'ظهر', 'حقائب الظهر', 'حقيبة ظهر']) {
      expect(found(word), word).toEqual(backpacks);
    }
    expect(found('الأخضر')).toEqual(greens);
  });

  it('finds a model by its whole number, in any digits', () => {
    for (const number of ['102', '۱۰۲', '١٠٢', 'مدل ۱۰۲', 'model 102', 'موديل ١٠٢']) {
      expect(found(number), number).toEqual(backpacks);
    }
    expect(found('10')).toEqual([]);
    expect(found('102 سبز')).toEqual(['102-1']);
  });

  it('finds the one bag its code names, as its page gives it', () => {
    for (const code of [
      '102-1',
      '۱۰۲-۱',
      '١٠٢-١',
      '۱۰۲ - ۱',
      '۱۰۲–۱',
      'کیف ۱۰۲-۱',
      'کد کیف: ۱۰۲-۱',
      'رمز الحقيبة: ١٠٢-١',
      'Bag code: 102-1',
      '102-1 سبز',
    ]) {
      expect(found(code), code).toEqual(['102-1']);
    }
    // A bag that is not there is not another of its model, and a code still being typed is the model.
    expect(found('102-9')).toEqual([]);
    expect(found('102-1 سرمه‌ای')).toEqual([]);
    expect(found('102-')).toEqual(backpacks);
  });

  it('does not take a code for a number, nor lose a name with such numbers in it', () => {
    const named = catalogs.map((catalog) => ({
      ...catalog,
      bags: catalog.bags.map((bag) => ({
        ...bag,
        number: bag.number === 103 ? 1021 : bag.number,
        name: bag.number === 101 ? { ...bag.name, text: 'ساک 20-30' } : bag.name,
      })),
    }));
    const foundIn = (search: string) =>
      cardsFound(cardsOf(named[0]!), search, { catalogs: named, ...words }).map((card) => `${card.number}-${card.key}`);

    expect(foundIn('102-1')).toEqual(['102-1']);
    expect(foundIn('1021')).toEqual(['1021-1']);
    expect(foundIn('ساک 20-30')).toEqual(['101-1', '101-2']);
  });

  it('never fails on a word true of every bag', () => {
    for (const words of [
      'کیف سبز',
      'کیف‌های سبز',
      'کیف های سبز یلفان',
      'کیف پارچه ای رنگ سبز',
      'حقيبة أخضر',
      'green bags',
    ]) {
      expect(found(words), words).toEqual(greens);
    }
    expect(found('کوله‌ی سبز')).toEqual(['102-1']);
    expect(found('کوله های سبز')).toEqual(['102-1']);
    expect(found('کیف')).toEqual(every);
    // The two words are a group's name together, and only its bags have both.
    expect(found('کیف دستی')).toEqual(['103-1']);
  });

  it('takes a word true of every bag whole, so half a name does not find them all', () => {
    // The starts of «پارچه», «مدل», «رنگ», "model" and "fabric".
    for (const half of ['پار', 'مد', 'ر', 'mo', 'fab', 'کوله ر']) {
      expect(found(half), half).toEqual([]);
    }
  });

  it('finds every bag for nothing typed, and by the page’s own names when the other languages cannot be read', () => {
    expect(found('')).toEqual(every);
    expect(found('الوند', [catalogs[0]!])).toEqual(['101-1', '101-2']);
    expect(found('Alvand', [catalogs[0]!])).toEqual([]);
    // The colours' words are the store's own, never the API's: every language's are there.
    expect(found('green', [catalogs[0]!])).toEqual(greens);
    expect(found('green', catalogs, searchWords([messagesFor('fa')]))).toEqual([]);
  });
});

describe('what was typed', () => {
  it('is kept as typed, on one line', () => {
    expect(searchText('  كوله \n\t سبز ')).toBe('كوله سبز');
    expect(searchText('کوله‌پشتی')).toBe('کوله‌پشتی');
    // Marks that would turn the text around on the page.
    expect(searchText('\u202eکیف\u2066')).toBe('کیف');
    expect(searchText('<b>سبز</b>')).toBe('<b>سبز</b>');
  });

  it('is nothing when it has no letter or digit to look for', () => {
    expect(['', '   ', '؟', '…!', '\u200c', '👜'].map(searchText)).toEqual(['', '', '', '', '', '']);
  });

  it('is cut where it is no longer read, never through a character', () => {
    expect(searchText('س'.repeat(500))).toHaveLength(longestSearch);
    const cut = searchText(`${'س'.repeat(longestSearch - 1)}👜👜`);
    expect([...cut]).toHaveLength(longestSearch);
    // Half a character would throw here, and the page with it.
    expect(() => encodeURIComponent(cut)).not.toThrow();
    expect(() => encodeURIComponent(searchText('کیف \ud83d'))).not.toThrow();
  });

  it('is compared as words of plain letters and digits', () => {
    expect(wordsOf('كـيفِ آبيِ، ۱۰۳/Café')).toEqual(['کیف', 'ابی', '103', 'cafe']);
    expect(wordsOf('‌')).toEqual([]);
  });
});
