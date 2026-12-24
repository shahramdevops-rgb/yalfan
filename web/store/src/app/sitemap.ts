import type { MetadataRoute } from 'next';
import { catalogIn } from '../catalog/catalog';
import { firstLocale } from '../i18n/locales';
import { sitemapEntries } from '../i18n/sitemap';
import { bagPath, bagsPath, contactPath, storyPath } from '../shell/links';

/**
 * /sitemap.xml: every page of the store a search engine should know, each with its other languages
 * (hreflang): the first page, the list of every bag, each group's, each model's page, once whatever
 * patterns it has, and the story and the contact page. 11.6 adds the rest of search (a sitemap per language, Search Console). A
 * catalog that cannot be read fails it: a search engine asks again later, where a list without the
 * groups and the bags would tell it they are gone.
 */
export default async function sitemap(): Promise<MetadataRoute.Sitemap> {
  // The groups' ids and the models' numbers are the same in every language (ADR 0060).
  const { groups, bags } = await catalogIn(firstLocale);
  return sitemapEntries([
    '',
    bagsPath(),
    ...groups.map((group) => bagsPath({ group: group.id })),
    ...bags.map((bag) => bagPath(bag.number)),
    storyPath,
    contactPath,
  ]);
}
