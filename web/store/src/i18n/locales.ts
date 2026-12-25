// The store's three languages (ADR 0060 point 5, ADR 0061): each is the first part of every address,
// `/fa/…`, `/ar/…`, `/en/…`, as the API's own `/store/{locale}/…` is.

export const locales = ['fa', 'ar', 'en'] as const;

export type Locale = (typeof locales)[number];

/** The language the store opens in, and the one a search engine is sent to when none fits. */
export const firstLocale: Locale = 'fa';

export function isLocale(value: string): value is Locale {
  return (locales as readonly string[]).includes(value);
}

/** Persian and Arabic run right to left, English left to right. */
export function directionOf(locale: Locale): 'rtl' | 'ltr' {
  return locale === 'en' ? 'ltr' : 'rtl';
}

/**
 * Each language by its own name, in its own script, as the language switch shows it: the same on
 * every page, so a visitor finds his own language whatever page he is on. Not words of a page, so
 * not in the message files.
 */
export const languageNames: Record<Locale, { short: string; full: string }> = {
  fa: { short: 'فا', full: 'فارسی' },
  ar: { short: 'عر', full: 'العربية' },
  en: { short: 'EN', full: 'English' },
};

/**
 * The same page in another language: the language, the first part of the path, is replaced and the
 * rest kept, the query too, so a filtered list stays filtered (its filters are named the same in
 * every language). A path with no language of the store's gets the language in front.
 */
export function pathIn(locale: Locale, pathname: string, search = ''): string {
  const [, first = '', ...rest] = pathname.split('/');
  const tail = isLocale(first) ? rest : [first, ...rest].filter((part) => part !== '');
  const path = ['', locale, ...tail].join('/').replace(/\/$/, '');
  return search && search !== '?' ? `${path}${search.startsWith('?') ? search : `?${search}`}` : path;
}
