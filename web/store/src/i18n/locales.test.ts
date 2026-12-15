import { describe, expect, it } from 'vitest';
import { alternatesFor } from './alternates';
import { directionOf, isLocale, pathIn } from './locales';
import { ar } from './ar';
import { en } from './en';
import { fa } from './fa';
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
    const entries = sitemapEntries(['']);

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
});

describe('the message files', () => {
  /** Every key of a message file, as `section.key`. */
  const keys = (messages: object): string[] =>
    Object.entries(messages).flatMap(([section, words]) =>
      Object.keys(words as object).map((key) => `${section}.${key}`),
    );

  // The type already demands every field; this keeps an empty one, or Persian left in place of a
  // translation, from passing.
  it.each([
    ['ar', ar],
    ['en', en],
  ])('%s has every word Persian has, none empty and none still in Persian', (_, messages) => {
    expect(keys(messages)).toEqual(keys(fa));
    for (const [section, words] of Object.entries(messages)) {
      for (const [key, text] of Object.entries(words as Record<string, string>)) {
        expect(text.trim(), `${section}.${key}`).not.toBe('');
        expect(text, `${section}.${key}`).not.toBe(
          (fa as unknown as Record<string, Record<string, string>>)[section]?.[key],
        );
      }
    }
  });
});
