import type { Locale } from '../i18n/locales';

/**
 * One copy of the catalog per language, kept on the store's server (ADR 0060's consequences, ADR
 * 0061): every page reads its copy, and the API is asked again only when the copy is a minute old,
 * so a visit costs no trip to the API, which matters if the store is served from abroad (11.2b).
 *
 * - A fresh copy is answered as it is.
 * - An old copy is answered at once and renewed behind it, so no visitor waits for the API.
 * - A copy whose renewal fails stays, until a renewal works: a short break in the API does not
 *   take the store down. The failure is reported, and the API is not asked again for a short
 *   while, so an API that is down is not asked once a visit, nor the log filled with a line a visit.
 * - With no copy yet, the visitor waits for the first; if it fails, the page fails (the error page).
 * - One request per language at a time, however many visitors ask together.
 *
 * Written here rather than left to Next.js's own data cache, whose behaviour changed in each major
 * version (14, 15, 16): this one's is tested below, with a clock the test moves.
 */
export interface ShelfOptions<T> {
  load: (locale: Locale) => Promise<T>;
  /** Milliseconds since some fixed moment; the test's own clock, `Date.now` on the server. */
  now: () => number;
  maxAgeMs: number;
  /** After a renewal fails, how long the old copy is answered before the API is asked again. */
  retryAfterMs: number;
  onError: (locale: Locale, error: unknown) => void;
}

export function createShelf<T>({ load, now, maxAgeMs, retryAfterMs, onError }: ShelfOptions<T>) {
  /** Each language's copy, and when the API is next asked for it. */
  const copies = new Map<Locale, { value: T; renewAt: number }>();
  const pending = new Map<Locale, Promise<T>>();

  function renew(locale: Locale): Promise<T> {
    let request = pending.get(locale);
    if (!request) {
      request = load(locale)
        .then((value) => {
          copies.set(locale, { value, renewAt: now() + maxAgeMs });
          return value;
        })
        .finally(() => pending.delete(locale));
      pending.set(locale, request);
    }
    return request;
  }

  return async function read(locale: Locale): Promise<T> {
    const copy = copies.get(locale);
    if (!copy) {
      return renew(locale);
    }
    if (now() >= copy.renewAt && !pending.has(locale)) {
      renew(locale).catch((error: unknown) => {
        copies.set(locale, { value: copy.value, renewAt: now() + retryAfterMs });
        onError(locale, error);
      });
    }
    return copy.value;
  };
}
