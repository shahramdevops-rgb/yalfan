import { describe, expect, it } from 'vitest';
import { alternatesFor, offeredAs } from './alternates';
import { directionOf, isLocale, pathIn } from './locales';
import { ar } from './ar';
import { en } from './en';
import { fa } from './fa';
import type { Messages } from './messages';
import { codeIn, countIn, fill, numberIn } from './numbers';
import { sitemapEntries } from './sitemap';

describe('the store’s languages', () => {
  it('knows only fa, ar and en, in lower case, as the API does', () => {
    expect(['fa', 'ar', 'en'].every(isLocale)).toBe(true);
    expect(['FA', 'fa-IR', 'de', '', 'bags'].some(isLocale)).toBe(false);
  });

  it('lays Persian and Arabic out right to left and English left to right', () => {
    expect([directionOf('fa'), directionOf('ar'), directionOf('en')]).toEqual(['rtl', 'rtl', 'ltr']);
  });
});

describe('the same page in another language', () => {
  it('replaces the language and keeps the rest of the path and the query', () => {
    expect(pathIn('ar', '/fa')).toBe('/ar');
    expect(pathIn('en', '/fa/bags/101', 'p=3')).toBe('/en/bags/101?p=3');
    expect(pathIn('fa', '/en/bags', '?group=a%20b')).toBe('/fa/bags?group=a%20b');
  });

  it('drops a trailing slash and an empty query', () => {
    expect(pathIn('fa', '/ar/bags/')).toBe('/fa/bags');
    expect(pathIn('en', '/fa', '')).toBe('/en');
    expect(pathIn('en', '/fa', '?')).toBe('/en');
  });

  it('puts the language in front of a path that has none of the store’s', () => {
    expect(pathIn('fa', '/')).toBe('/fa');
    expect(pathIn('ar', '/de/x')).toBe('/ar/de/x');
  });
});

describe('a page’s addresses for search engines', () => {
  it('names the page itself, its three languages and Persian for any other', () => {
    expect(alternatesFor('ar', '/bags')).toEqual({
      canonical: '/ar/bags',
      languages: { fa: '/fa/bags', ar: '/ar/bags', en: '/en/bags', 'x-default': '/fa/bags' },
    });
    expect(alternatesFor('en').canonical).toBe('/en');
  });

  it('lists each page once per language in the sitemap, every address absolute', () => {
    const entries = sitemapEntries([{ path: '' }]);

    expect(entries.map((entry) => entry.url)).toEqual([
      'https://yalfan.ir/fa',
      'https://yalfan.ir/ar',
      'https://yalfan.ir/en',
    ]);
    expect(entries[1]?.alternates.languages).toEqual({
      fa: 'https://yalfan.ir/fa',
      ar: 'https://yalfan.ir/ar',
      en: 'https://yalfan.ir/en',
      'x-default': 'https://yalfan.ir/fa',
    });
  });

  it('names only the languages a page is offered in', () => {
    const entries = sitemapEntries([{ path: '/bags/107', written: ['fa', 'ar'] }]);

    expect(entries.map((entry) => entry.url)).toEqual([
      'https://yalfan.ir/fa/bags/107',
      'https://yalfan.ir/ar/bags/107',
    ]);
    expect(Object.keys(entries[0]!.alternates.languages)).toEqual(['fa', 'ar', 'x-default']);
  });

  it('keeps a page from search engines while its name is not in its language', () => {
    const [persian, english] = [
      { text: 'الوند', lang: 'fa' },
      { text: 'Alvand', lang: 'en' },
    ] as const;
    expect(offeredAs('en', '/bags/109', [english]).alternates?.canonical).toBe('/en/bags/109');
    expect(offeredAs('en', '/bags', []).alternates?.canonical).toBe('/en/bags');
    expect(offeredAs('en', '/bags/109', [english, persian])).toEqual({ robots: { index: false } });
  });
});

describe('the message files', () => {
  /**
   * The words of a message file by `section.key`, without the counted ones, whose forms differ by
   * language, and the other names of colours, which each language has of its own.
   */
  const wordsOf = (messages: Messages): Record<string, string> => {
    const sections = Object.entries(messages).filter(([section]) => section !== 'counts' && section !== 'alsoColours');
    return Object.fromEntries(
      sections.flatMap(([section, words]) =>
        Object.entries(words as Record<string, string>).map(([key, text]) => [`${section}.${key}`, text]),
      ),
    );
  };
  const holes = (text: string) => [...text.matchAll(/\{\w+\}/g)].map(([hole]) => hole).sort();

  // The type already demands every field; this keeps an empty one, or Persian left in place of a
  // translation, from passing.
  it.each([
    ['ar', ar],
    ['en', en],
  ])('%s has every word Persian has, none empty and none still in Persian', (_, messages) => {
    const persian = wordsOf(fa);
    const words = wordsOf(messages);
    expect(Object.keys(words)).toEqual(Object.keys(persian));
    for (const [key, text] of Object.entries(words)) {
      expect(text.trim(), key).not.toBe('');
      expect(text, key).not.toBe(persian[key]);
      // What is filled into the sentence is the same in every language.
      expect(holes(text), key).toEqual(holes(persian[key] ?? ''));
    }
  });

  it.each([
    ['ar', ar],
    ['en', en],
  ])('%s has a count in every form its own rules ask for', (locale, messages) => {
    const forms = new Intl.PluralRules(locale).resolvedOptions().pluralCategories;
    expect(Object.keys(messages.counts.bags).sort()).toEqual([...forms].sort());
  });
});

describe('numbers and counts', () => {
  it('writes a number in the digits of its language', () => {
    expect([numberIn('fa', 1405), numberIn('ar', 14), numberIn('en', 1405)]).toEqual(['۱٬۴۰۵', '١٤', '1,405']);
  });

  it('writes a code in the digits of its language, as on the label, never grouped', () => {
    expect([codeIn('fa', '1109-12'), codeIn('ar', '1109-12'), codeIn('en', '1109-12')]).toEqual([
      '۱۱۰۹-۱۲',
      '١١٠٩-١٢',
      '1109-12',
    ]);
  });

  it('counts bags as each language does', () => {
    expect([0, 1, 14].map((count) => countIn('fa', fa.counts.bags, count))).toEqual(['۰ کیف', '۱ کیف', '۱۴ کیف']);
    expect([1, 14].map((count) => countIn('en', en.counts.bags, count))).toEqual(['1 bag', '14 bags']);
    expect([0, 1, 2, 3, 14, 100].map((count) => countIn('ar', ar.counts.bags, count))).toEqual([
      'لا حقائب',
      'حقيبة واحدة',
      'حقيبتان',
      '٣ حقائب',
      '١٤ حقيبة',
      '١٠٠ حقيبة',
    ]);
  });

  it('fills the holes of a sentence and leaves one it has no value for', () => {
    expect(fill('صفحهٔ {page} از {pages}', { page: '۱', pages: '۲' })).toBe('صفحهٔ ۱ از ۲');
    expect(fill('{title}', {})).toBe('{title}');
  });
});
