import type { MetadataRoute } from 'next';
import { cardsOf } from '../catalog/cards';
import { catalogIn } from '../catalog/catalog';
import { subjectLists } from '../catalog/choice';
import { firstLocale } from '../i18n/locales';
import { sitemapEntries } from '../i18n/sitemap';
import { addressOf, bagPath, bagsPath, contactPath, storyPath } from '../shell/links';

/**
 * /sitemap.xml: every page of the store a search engine should know, each with its other languages
 * (hreflang): the first page, the list of every bag, each group's, each print's and each colour's with bags
 * enough (ADR 0088), each model's page, once whatever patterns it has, and the story and the contact page. One
 * file for the three languages, which Google takes as well as one for each. A catalog that cannot be read fails
 * it: a search engine asks again later, where a list without the groups and the bags would tell it they are gone.
 */
export default async function sitemap(): Promise<MetadataRoute.Sitemap> {
  // The groups', the prints' and the models' addresses are the same in every language (ADR 0060, ADR 0090).
  const catalog = await catalogIn(firstLocale);
  const { groups, bags } = catalog;
  return sitemapEntries([
    '',
    bagsPath(),
    ...groups.map((group) => bagsPath({ group: addressOf(group) })),
    ...subjectLists(catalog, cardsOf(catalog)).map((list) => bagsPath(list)),
    ...bags.map((bag) => bagPath(bag.number)),
    storyPath,
    contactPath,
  ]);
}
