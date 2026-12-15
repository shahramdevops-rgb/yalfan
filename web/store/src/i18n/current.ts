import { notFound } from 'next/navigation';
import { locale } from 'next/root-params';
import { firstLocale, isLocale, type Locale } from './locales';

// The page's language is the first part of its address, read on the server by any part of the page
// (Next.js's root parameters), so a header or a "not found" needs no prop to know it.

/**
 * The language of a page: an address whose first part is no language of the store's (/de, /fa-IR) is
 * a page that does not exist, answered with 404 and src/app/[locale]/not-found.tsx.
 */
export async function currentLocale(): Promise<Locale> {
  const value = await locale();
  if (!isLocale(value)) {
    notFound();
  }
  return value;
}

/**
 * The language the frame (the layout, its header and footer, and "not found") is drawn in: the
 * page's, or Persian, the store's first, for an address with no language of the store's. So /de is
 * the store's own "not found", in Persian and inside the store, rather than Next.js's bare English
 * one: every address matches the language's segment, so no page of Next.js's own is ever reached.
 */
export async function frameLocale(): Promise<Locale> {
  const value = await locale();
  return isLocale(value) ? value : firstLocale;
}
