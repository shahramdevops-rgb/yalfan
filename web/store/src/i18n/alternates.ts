import { firstLocale, locales, type Locale } from './locales';

/**
 * Where the store is served, for the addresses a search engine reads: each page's own (canonical),
 * its other languages (hreflang) and the sitemap's. The public store is yalfan.ir (11.7);
 * `YALFAN_STORE_URL` names another, such as a check's own address.
 */
export function storeOrigin(): URL {
  return new URL(process.env.YALFAN_STORE_URL ?? 'https://yalfan.ir');
}

/** A path of the store as a whole address, as a search engine and a messenger must have it. */
export function absoluteUrl(path: string): string {
  return new URL(path, storeOrigin()).href;
}

/**
 * A page's own address and its versions in the store's three languages, for `hreflang`, with
 * Persian as the one for a visitor whose language is none of them (`x-default`), as `/` sends him
 * there. `path` is the page's path after the language, `''` for the first page or `/bags`.
 */
export function alternatesFor(locale: Locale, path = '') {
  const languages: Record<string, string> = {};
  for (const each of locales) {
    languages[each] = `/${each}${path}`;
  }
  languages['x-default'] = `/${firstLocale}${path}`;
  return { canonical: `/${locale}${path}`, languages };
}
