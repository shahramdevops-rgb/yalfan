import { connection } from 'next/server';
import createClient from 'openapi-fetch';
import { locales, type Locale } from '../i18n/locales';
import type { components, paths } from '../shared/api/schema';
import { createShelf } from './shelf';

// The catalog, read from the store's door of the API (ADR 0060) by the store's own server, never by
// the browser: the API's address stays on the server, and a visitor's page arrives whole.

export type StoreCatalog = components['schemas']['StoreCatalog'];
export type StoreOption = components['schemas']['StoreOption'];
export type StoreText = components['schemas']['StoreText'];

/**
 * The API's address as the store's server reaches it: in the stack, the API's own name on the
 * stack's network (11.2b); on the developer's machine, the API run from the host.
 */
function apiUrl(): string {
  const url = process.env.YALFAN_API_URL;
  if (url) {
    return url;
  }
  if (process.env.NODE_ENV === 'production') {
    // A production store that silently asked localhost would only show its error page.
    throw new Error('YALFAN_API_URL is not set: the store does not know where the API is.');
  }
  return 'http://localhost:5080';
}

/** A request that hangs is given up after this long, so it cannot hold a page or the next renewal. */
const timeoutMs = 5_000;

async function loadCatalog(locale: Locale): Promise<StoreCatalog> {
  const client = createClient<paths>({ baseUrl: apiUrl() });
  const { data, response } = await client.GET('/store/{locale}/catalog', {
    params: { path: { locale } },
    // Kept by the shelf below, not by Next.js's data cache as well.
    cache: 'no-store',
    signal: AbortSignal.timeout(timeoutMs),
  });
  if (!data) {
    throw new Error(`The store's API answered ${response.status} for the ${locale} catalog.`);
  }
  return data;
}

const shelf = createShelf({
  load: loadCatalog,
  now: () => Date.now(),
  // The API lets its answer be kept a minute (ADR 0060 point 19): a change made in the panel shows
  // in the store about a minute later, from the visit after the copy is renewed.
  maxAgeMs: 60_000,
  // While the API is down, it is asked again every ten seconds, not on every visit: soon enough that
  // the store catches up within moments of its return, seldom enough to leave it alone meanwhile.
  retryAfterMs: 10_000,
  onError: (locale, error) => console.error(`The ${locale} catalog could not be renewed; the last copy stays.`, error),
});

/** The catalog in a language. Every page that shows it is drawn for each visit, from the copy. */
export async function catalogIn(locale: Locale): Promise<StoreCatalog> {
  await connection();
  return shelf(locale);
}

/**
 * The catalogs a search looks in: the page's own, and those of the store's other languages, whose
 * names find the same bags (search.ts). One of those that cannot be read is left out, so the search
 * still finds by the page's own names.
 */
export async function catalogsToSearch(own: StoreCatalog, locale: Locale): Promise<StoreCatalog[]> {
  const others = locales.filter((each) => each !== locale);
  const read = await Promise.all(
    others.map((other) =>
      catalogIn(other).catch((error: unknown) => {
        console.error(`The ${other} catalog could not be read; the search looks without it.`, error);
        return null;
      }),
    ),
  );
  return [own, ...read.filter((catalog) => catalog !== null)];
}
