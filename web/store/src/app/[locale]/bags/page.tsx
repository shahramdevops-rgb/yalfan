import type { Metadata } from 'next';
import Link from 'next/link';
import { BagCards } from '../../../catalog/BagCards';
import { cardsOf } from '../../../catalog/cards';
import { catalogIn, catalogsToSearch } from '../../../catalog/catalog';
import {
  canonicalQuery,
  cardsIn,
  choiceIn,
  pageIn,
  relOf,
  withoutFilters,
  withoutSearch,
} from '../../../catalog/choice';
import { Filters } from '../../../catalog/Filters';
import { LocalText } from '../../../catalog/LocalText';
import { Pager } from '../../../catalog/Pager';
import { cardsFound } from '../../../catalog/search';
import { alternatesFor } from '../../../i18n/alternates';
import { currentLocale } from '../../../i18n/current';
import { locales } from '../../../i18n/locales';
import { messagesFor } from '../../../i18n/messages';
import { fill, numberIn } from '../../../i18n/numbers';
import { bagsPath, links } from '../../../shell/links';
import { boxLink, textLink } from '../../../shell/linkStyles';

type Props = PageProps<'/[locale]/bags'>;

/** What an address of the list shows: the search and the choice in it, and that page of the bags they leave. */
async function listAt({ searchParams }: Props) {
  const locale = await currentLocale();
  const query = await searchParams;
  const catalog = await catalogIn(locale);
  const every = cardsOf(catalog);
  const choice = choiceIn(query, catalog);
  // The search first: the groups and colours offered are then only those of the bags it found.
  const cards = choice.search
    ? cardsFound(every, choice.search, {
        catalogs: await catalogsToSearch(catalog, locale),
        everyBag: locales.map((each) => messagesFor(each).search.everyBag),
      })
    : every;
  const chosen = cardsIn(cards, choice);
  return {
    locale,
    words: messagesFor(locale),
    catalog,
    empty: every.length === 0,
    cards,
    choice,
    count: chosen.length,
    ...pageIn(query, chosen),
  };
}

export async function generateMetadata(props: Props): Promise<Metadata> {
  const { locale, words, choice, page } = await listAt(props);
  const numbered = (title: string) =>
    page > 1 ? fill(words.list.pageTitle, { title, page: numberIn(locale, page) }) : title;
  if (choice.search) {
    // Not for a search engine to keep (ADR 0065): every word anyone types, or writes into a link,
    // would be a page of the store. So it has no canonical or other languages either.
    return { title: numbered(fill(words.list.searchTitle, { search: choice.search })), robots: { index: false } };
  }
  const title = choice.group?.name.text ?? words.shell.all;
  return {
    title: numbered(title),
    description: choice.group ? fill(words.list.groupDescription, { group: title }) : words.list.description,
    alternates: alternatesFor(locale, bagsPath(canonicalQuery(choice, page))),
  };
}

/**
 * Every bag, or those a visitor searched for (11.3d) and chose by group and colour (11.3), as drawn: the
 * title on the tint, the filters in view, then the cards. The words searched for stand under the
 * title, since a phone's search is behind its sign and the visitor would wonder at so few bags. Drawn
 * whole by the server for each address.
 */
export default async function BagsPage(props: Props) {
  const { locale, words, catalog, empty, cards, choice, count, shown, page, pages } = await listAt(props);
  return (
    <div className="pb-page-end">
      <div className="bg-tint">
        <div className="wrap grid gap-[0.3rem] py-[clamp(1.75rem,4vw,3rem)]">
          <h1 className="display text-page-title leading-[1.35] text-balance">
            {choice.group ? <LocalText value={choice.group.name} locale={locale} /> : words.shell.all}
          </h1>
          {choice.search && (
            <p className="flex flex-wrap items-baseline gap-x-2 text-sm text-muted">
              {words.list.searched}
              {/* In whatever language it was typed: its own direction, and never past the screen's edge. */}
              <bdi className="min-w-0 wrap-anywhere text-ink">{choice.search}</bdi>
              <Link
                href={links.bags(locale, withoutSearch(choice))}
                rel={relOf(withoutSearch(choice))}
                className={`${textLink} ms-2 py-1 text-ink`}
              >
                {words.list.clearSearch}
              </Link>
            </p>
          )}
        </div>
      </div>
      <div className="wrap">
        {empty ? (
          <p className="py-16 text-ink-soft">{words.list.nothingYet}</p>
        ) : cards.length === 0 ? (
          <div className="grid justify-items-center gap-4 py-16 text-center text-muted">
            <p className="max-w-[28rem] text-balance">{words.list.noneFound}</p>
            <Link href={links.bags(locale)} className={boxLink}>
              {words.home.seeAllBags}
            </Link>
          </div>
        ) : (
          <>
            <Filters locale={locale} words={words} catalog={catalog} cards={cards} choice={choice} count={count} />
            {count > 0 ? (
              <BagCards cards={shown} locale={locale} heading="h2" />
            ) : (
              <div className="grid justify-items-center gap-4 py-16 text-center text-muted">
                <p>{words.list.none}</p>
                <Link
                  href={links.bags(locale, withoutFilters(choice))}
                  rel={relOf(withoutFilters(choice))}
                  className={boxLink}
                >
                  {words.list.clear}
                </Link>
              </div>
            )}
            {pages > 1 && <Pager page={page} pages={pages} locale={locale} words={words.list} choice={choice} />}
          </>
        )}
      </div>
    </div>
  );
}
