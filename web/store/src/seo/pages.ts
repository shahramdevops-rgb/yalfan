import type { BagCard } from '../catalog/cards';
import type { StoreCatalog, StoreText } from '../catalog/catalog';
import { subjectLists } from '../catalog/choice';
import { locales, type Locale } from '../i18n/locales';
import type { SitemapPage } from '../i18n/sitemap';
import {
  addressOf,
  bagPath,
  bagsPath,
  contactPath,
  numberNamed,
  privacyPath,
  storyPath,
  termsPath,
} from '../shell/links';

/**
 * Every page of the store a search engine should know: the first page, the list of every bag, each group's, each print's
 * and each colour's with bags enough (ADR 0088), each model's page, once whatever patterns it has, and the workshop's own.
 * What is named by the workshop only in the languages its name is written in (`offeredAs`, ADR 0097). `cards` are the
 * first catalog's: the addresses are the same in every language (ADR 0060, ADR 0090).
 */
export function sitemapPages(catalogs: Record<Locale, StoreCatalog>, cards: readonly BagCard[]): SitemapPage[] {
  const { groups, bags } = catalogs.fa;
  /** The languages in which something of the catalog, the same number in each, has its name. */
  const writtenIn = (
    number: number,
    named: (catalog: StoreCatalog) => readonly { number: number; name: StoreText }[],
  ) => locales.filter((locale) => named(catalogs[locale]).find((each) => each.number === number)?.name.lang === locale);
  return [
    { path: '' },
    { path: bagsPath() },
    ...groups.map((group) => ({
      path: bagsPath({ group: addressOf(group) }),
      written: writtenIn(group.number, (catalog) => catalog.groups),
    })),
    ...subjectLists(catalogs.fa, cards).map((list) => {
      const print = numberNamed(list.prints?.[0] ?? '');
      // A colour's words are the store's own, in every language.
      return {
        path: bagsPath(list),
        written: print === null ? undefined : writtenIn(print, (catalog) => catalog.prints),
      };
    }),
    ...bags.map(({ number }) => ({ path: bagPath(number), written: writtenIn(number, (catalog) => catalog.bags) })),
    { path: storyPath },
    { path: contactPath },
    { path: termsPath },
    { path: privacyPath },
  ];
}
