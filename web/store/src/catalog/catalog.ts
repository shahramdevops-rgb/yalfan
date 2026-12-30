import { connection } from 'next/server';
import createClient from 'openapi-fetch';
import { locales, type Locale } from '../i18n/locales';
import { apiUrl } from './api';
import type { components, paths } from '../shared/api/schema';
import { createShelf } from './shelf';

// The catalog and each bag, read from the store's door of the API (ADR 0060) by the store's own
// server, never by the browser: the API's address stays on the server, and a visitor's page arrives
// whole.

export type StoreCatalog = components['schemas']['StoreCatalog'];
export type StoreBag = components['schemas']['StoreBag'];
export type StorePattern = components['schemas']['StorePattern'];
export type StoreOption = components['schemas']['StoreOption'];
/** A group or a print, known by its number, with the word its address is read by (ADR 0090), or none. */
export type StoreTag = components['schemas']['StoreTag'];
/** A group of bags, with the photo the workshop put in for it on the first page (ADR 0087), or none. */
export type StoreGroup = components['schemas']['StoreGroup'];
/** The workshop's own photos on the first page, each null while the page shows the bags' in its place. */
export type StorePage = components['schemas']['StorePage'];
/** The workshop's texts on every bag's page (ADR 0095), each null while it has written none. */
export type StoreNotes = components['schemas']['StoreNotes'];
/** One of a model's sizes, with how large a bag of it is. */
export type StoreSize = components['schemas']['StoreSize'];
/** How large a bag is, in centimetres, each null when the workshop has not typed it (ADR 0081). */
export type StoreMeasures = components['schemas']['MeasuresDetails'];
export type StoreText = components['schemas']['StoreText'];
/** One of the thirteen colours a bag is found by, guessed from its photo (ADR 0069); each language has its words. */
export type ColourCode = components['schemas']['ColourFamily'];

/** A request that hangs is given up after this long, so it cannot hold a page or the next renewal. */
const timeoutMs = 5_000;

/** One request to the API. */
const requestOptions = () =>
  ({
    // Kept by the shelves below, not by Next.js's data cache as well.
    cache: 'no-store',
    signal: AbortSignal.timeout(timeoutMs),
  }) as const;

async function loadCatalog(locale: Locale): Promise<StoreCatalog> {
  const client = createClient<paths>({ baseUrl: apiUrl() });
  const { data, response } = await client.GET('/store/{locale}/catalog', {
    params: { path: { locale } },
    ...requestOptions(),
  });
  if (!data) {
    throw new Error(`The store's API answered ${response.status} for the ${locale} catalog.`);
  }
  return data;
}

/** A bag's page, or nothing when the store no longer shows it. */
async function loadBag(locale: Locale, number: number): Promise<StoreBag | null> {
  const client = createClient<paths>({ baseUrl: apiUrl() });
  const { data, response } = await client.GET('/store/{locale}/bags/{number}', {
    params: { path: { locale, number } },
    ...requestOptions(),
  });
  if (data) {
    return data;
  }
  if (response.status === 404) {
    return null;
  }
  throw new Error(`The store's API answered ${response.status} for bag ${number} in ${locale}.`);
}

/** How long each copy is kept, the same for the catalog and for a bag. */
const ages = {
  now: () => Date.now(),
  // The API lets its answer be kept a minute (ADR 0060 point 19): a change made in the panel shows
  // in the store about a minute later, from the visit after the copy is renewed.
  maxAgeMs: 60_000,
  // A copy nobody has opened for ten minutes is renewed before it is shown: a bag's page may go
  // days without a visit, and its first visitor should see the bag as it is today (ADR 0066).
  waitAfterMs: 600_000,
  // While the API is down, it is asked again every ten seconds, not on every visit: soon enough that
  // the store catches up within moments of its return, seldom enough to leave it alone meanwhile.
  retryAfterMs: 10_000,
};

const shelf = createShelf<Locale, StoreCatalog>({
  ...ages,
  load: loadCatalog,
  onError: (locale, error) => console.error(`The ${locale} catalog could not be renewed; the last copy stays.`, error),
});

const bagShelf = (locale: Locale) =>
  createShelf<number, StoreBag | null>({
    ...ages,
    load: (number) => loadBag(locale, number),
    onError: (number, error) =>
      console.error(`Bag ${number} in ${locale} could not be renewed; the last copy stays.`, error),
  });
const bagShelves: Record<Locale, ReturnType<typeof bagShelf>> = {
  fa: bagShelf('fa'),
  ar: bagShelf('ar'),
  en: bagShelf('en'),
};

/** The catalog in a language. Every page that shows it is drawn for each visit, from the copy. */
export async function catalogIn(locale: Locale): Promise<StoreCatalog> {
  await connection();
  return shelf(locale);
}

/**
 * The bag an address names by its model's number, or nothing: a number no model of the store has, or
 * a model taken off it since the catalog's copy was made. The API is asked only for a number the
 * catalog has, so addresses made up by the thousand cost it nothing and fill no memory here.
 */
export async function bagIn(catalog: StoreCatalog, locale: Locale, number: string): Promise<StoreBag | null> {
  const known = catalog.bags.find((bag) => String(bag.number) === number);
  if (!known) {
    return null;
  }
  await connection();
  return bagShelves[locale](known.number);
}

/** The catalog and these bags read again at once, for an order refused because the page's copy of them was old (ADR 0100). */
export async function renewNow(locale: Locale, numbers: readonly number[]): Promise<void> {
  await shelf.renewNow(locale);
  const { bags } = await shelf(locale);
  const known = bags.flatMap(({ number }) => (numbers.includes(number) ? [number] : []));
  await Promise.all(known.map((number) => bagShelves[locale].renewNow(number)));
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
