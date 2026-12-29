import type { Metadata } from 'next';
import Link from 'next/link';
import { BagCards } from '../../../catalog/BagCards';
import { cardsOf } from '../../../catalog/cards';
import { catalogIn, catalogsToSearch } from '../../../catalog/catalog';
import {
  canonicalQuery,
  cardsIn,
  choiceIn,
  inOrder,
  pageIn,
  relOf,
  subjectOf,
  withoutFilters,
  withoutSearch,
} from '../../../catalog/choice';
import { Filters } from '../../../catalog/Filters';
import { listDescription, listTitle } from '../../../catalog/titles';
import { ListTitle } from '../../../catalog/ListTitle';
import { Pager } from '../../../catalog/Pager';
import { cardsFound, searchWords } from '../../../catalog/search';
import { offeredAs } from '../../../i18n/alternates';
import { currentLocale } from '../../../i18n/current';
import { locales } from '../../../i18n/locales';
import { messagesFor } from '../../../i18n/messages';
import { countIn, fill, numberIn } from '../../../i18n/numbers';
import { sharedAs } from '../../../seo/share';
import { wayTo } from '../../../seo/structured';
import { StructuredData } from '../../../seo/StructuredData';
import { bagsPath, links } from '../../../shell/links';
import { boxLink, crumbLink, textLink } from '../../../shell/linkStyles';

type Props = PageProps<'/[locale]/bags'>;

/** What an address of the list shows: the search and the choice in it, and that page of the bags they leave. */
async function listAt({ searchParams }: Props) {
  const locale = await currentLocale();
  const query = await searchParams;
  const catalog = await catalogIn(locale);
  const every = cardsOf(catalog);
  const choice = choiceIn(query, catalog);
  // The search first: the groups, prints and colours offered are then only those of the bags it found.
  const cards = choice.search
    ? cardsFound(every, choice.search, {
        catalogs: await catalogsToSearch(catalog, locale),
        ...searchWords(locales.map((each) => messagesFor(each))),
      })
    : every;
  const chosen = inOrder(cardsIn(cards, choice), choice.sort);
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
  const { locale, words, choice, count, shown, page } = await listAt(props);
  const numbered = (title: string) =>
    page > 1 ? fill(words.list.pageTitle, { title, page: numberIn(locale, page) }) : title;
  if (choice.search) {
    // Not for a search engine to keep (ADR 0065): every word anyone types, or writes into a link,
    // would be a page of the store. So it has no canonical or other languages either.
    return { title: numbered(fill(words.list.searchTitle, { search: choice.search })), robots: { index: false } };
  }
  const photo = shown.find((card) => card.photos.length > 0)?.photos[0];
  return {
    title: numbered(listTitle(choice, words)),
    description: listDescription(choice, words),
    ...offeredAs(
      locale,
      bagsPath(canonicalQuery(choice, page, count)),
      [...(choice.group ? [choice.group] : []), ...choice.prints].map(({ name }) => name),
    ),
    // A choice that leaves no bag is shared as a page with none of its own, the layout's way.
    ...(photo && { openGraph: sharedAs(locale, words, photo) }),
  };
}

/**
 * Every bag, or those a visitor searched for (11.3d) and chose by group, colour (11.3) and print (11.5d),
 * as drawn in the second look (11.0c): the way back, the title with how many bags the choice leaves, the
 * filters in their tinted box, then the cards. The words searched for stand under the title, since a phone's search
 * is behind its sign and the visitor would wonder at so few bags. Drawn whole by the server for each
 * address.
 */
export default async function BagsPage(props: Props) {
  const { locale, words, catalog, empty, cards, choice, count, shown, page, pages } = await listAt(props);
  const narrowed = choice.group !== null || choice.search !== '' || subjectOf(choice) !== null;
  return (
    <div className="wrap pb-page-end">
      {/* The way back under it, in a search engine's terms. A search is kept by none. */}
      {!choice.search && (
        <StructuredData
          data={wayTo(locale, [
            { name: words.shell.homePage, path: '' },
            ...(narrowed ? [{ name: words.shell.all, path: bagsPath() }] : []),
            { name: listTitle(choice, words) },
          ])}
        />
      )}
      <nav aria-label={words.bag.path} className="pt-[clamp(1.5rem,3.5vw,2.75rem)] text-caption text-muted">
        <ol className="flex flex-wrap items-center gap-x-2">
          <li>
            <Link href={links.home(locale)} className={crumbLink}>
              {words.shell.homePage}
            </Link>
          </li>
          {narrowed && (
            <li className="flex items-center gap-x-2">
              <span aria-hidden="true">/</span>
              <Link href={links.bags(locale)} className={crumbLink}>
                {words.shell.all}
              </Link>
            </li>
          )}
        </ol>
      </nav>
      <div className="grid gap-[0.3rem] pt-4 pb-[clamp(1.5rem,3vw,2.25rem)]">
        <div className="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1">
          <h1 className="display text-page-title leading-[1.3] text-balance">
            <ListTitle choice={choice} locale={locale} words={words} />
          </h1>
          {/* Read out when a choice changes it. Only beside the filters: with no bag to choose from, the
              page says so itself. */}
          {!empty && cards.length > 0 && (
            <p role="status" className="text-caption whitespace-nowrap text-muted">
              {countIn(locale, words.counts.bags, count)}
            </p>
          )}
        </div>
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
            <BagCards cards={shown} locale={locale} words={words} heading="h2" eager={firstRow} on="list" />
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
  );
}

/** The cards of the grid's first row on a computer, two rows on a phone: in view as the list opens. */
const firstRow = 4;
