import type { MetadataRoute } from 'next';
import { cardsOf } from '../catalog/cards';
import { catalogIn } from '../catalog/catalog';
import { sitemapPages } from '../seo/pages';
import { locales } from '../i18n/locales';
import { sitemapEntries } from '../i18n/sitemap';

/**
 * /sitemap.xml: every page of the store a search engine should know (seo/pages.ts), each with its other languages
 * (hreflang). One file for the three languages, which Google takes as well as one for each. A catalog that cannot be read
 * fails it: a search engine asks again later, where a list without the groups and the bags would tell it they are gone.
 */
export default async function sitemap(): Promise<MetadataRoute.Sitemap> {
  const [fa, ar, en] = await Promise.all(locales.map(catalogIn));
  return sitemapEntries(sitemapPages({ fa: fa!, ar: ar!, en: en! }, cardsOf(fa!)));
}
