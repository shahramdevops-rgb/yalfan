import type { MetadataRoute } from 'next';
import { catalogIn } from '../catalog/catalog';
import { firstLocale } from '../i18n/locales';
import { sitemapEntries } from '../i18n/sitemap';
import { bagsPath } from '../shell/links';

/**
 * /sitemap.xml: every page of the store a search engine should know, each with its other languages
 * (hreflang): the first page, the list of every bag and each group's. 11.3b adds each bag, 11.6 the
 * rest of search (a sitemap per language, Search Console). A catalog that cannot be read fails it: a
 * search engine asks again later, where a list without the groups would tell it they are gone.
 */
export default async function sitemap(): Promise<MetadataRoute.Sitemap> {
  // The groups' ids are the same in every language (ADR 0060).
  const { groups } = await catalogIn(firstLocale);
  return sitemapEntries(['', bagsPath(), ...groups.map((group) => bagsPath({ group: group.id }))]);
}
