import type { Metadata } from 'next';
import type { StoreText } from '../catalog/catalog';
import { firstLocale, locales, type Locale } from './locales';

/**
 * Where the store is served, for the addresses a search engine reads: each page's own (canonical),
 * its other languages (hreflang) and the sitemap's. The public store is yalfan.ir;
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
 * there. `path` is the page's path after the language, `''` for the first page or `/bags`; `written` the
 * languages it is offered in, when not in all three (`offeredAs`).
 */
export function alternatesFor(locale: Locale, path = '', written: readonly Locale[] = locales) {
  const languages: Record<string, string> = {};
  for (const each of written) {
    languages[each] = `/${each}${path}`;
  }
  languages['x-default'] = `/${firstLocale}${path}`;
  return { canonical: `/${locale}${path}`, languages };
}

/**
 * How a page of a bag, a group or a print is offered to search engines: by its address and its other languages, or, while
 * one of its `names` is not written in the page's language, not at all (task 11.7, ADR 0097). Whoever searches in English
 * for a bag would open a page headed in Persian; a visitor of the store still opens it, and it is offered from the day the
 * workshop types the name.
 */
export function offeredAs(
  locale: Locale,
  path: string,
  names: readonly StoreText[],
): Pick<Metadata, 'alternates' | 'robots'> {
  return names.every((name) => name.lang === locale)
    ? { alternates: alternatesFor(locale, path) }
    : { robots: { index: false } };
}
