import type { Metadata } from 'next';
import Link from 'next/link';
import { BagCards } from '../../../catalog/BagCards';
import { cardsOf } from '../../../catalog/cards';
import { catalogIn } from '../../../catalog/catalog';
import { canonicalQuery, cardsIn, choiceIn, pageIn } from '../../../catalog/choice';
import { Filters } from '../../../catalog/Filters';
import { LocalText } from '../../../catalog/LocalText';
import { Pager } from '../../../catalog/Pager';
import { alternatesFor } from '../../../i18n/alternates';
import { currentLocale } from '../../../i18n/current';
import { messagesFor } from '../../../i18n/messages';
import { fill, numberIn } from '../../../i18n/numbers';
import { bagsPath, links } from '../../../shell/links';
import { boxLink } from '../../../shell/linkStyles';

type Props = PageProps<'/[locale]/bags'>;

/** What an address of the list shows: the choice in it, and that page of the bags it leaves. */
async function listAt({ searchParams }: Props) {
  const locale = await currentLocale();
  const query = await searchParams;
  const catalog = await catalogIn(locale);
  const cards = cardsOf(catalog);
  const choice = choiceIn(query, catalog);
  const chosen = cardsIn(cards, choice);
  return { locale, words: messagesFor(locale), catalog, cards, choice, count: chosen.length, ...pageIn(query, chosen) };
}

export async function generateMetadata(props: Props): Promise<Metadata> {
  const { locale, words, choice, page } = await listAt(props);
  const title = choice.group?.name.text ?? words.shell.all;
  return {
    title: page > 1 ? fill(words.list.pageTitle, { title, page: numberIn(locale, page) }) : title,
    description: choice.group ? fill(words.list.groupDescription, { group: title }) : words.list.description,
    alternates: alternatesFor(locale, bagsPath(canonicalQuery(choice, page))),
  };
}

/**
 * Every bag, or those a visitor chose by group and colour (11.3), as drawn: the title on the tint, the
 * filters in view, then the cards. Drawn whole by the server for each address.
 */
export default async function BagsPage(props: Props) {
  const { locale, words, catalog, cards, choice, count, shown, page, pages } = await listAt(props);
  return (
    <div className="pb-page-end">
      <div className="bg-tint">
        <h1 className="wrap py-[clamp(1.75rem,4vw,3rem)] display text-page-title leading-[1.35] text-balance">
          {choice.group ? <LocalText value={choice.group.name} locale={locale} /> : words.shell.all}
        </h1>
      </div>
      <div className="wrap">
        {cards.length === 0 ? (
          <p className="py-16 text-ink-soft">{words.list.nothingYet}</p>
        ) : (
          <>
            <Filters locale={locale} words={words} catalog={catalog} cards={cards} choice={choice} count={count} />
            {count > 0 ? (
              <BagCards cards={shown} locale={locale} heading="h2" />
            ) : (
              <div className="grid justify-items-center gap-4 py-16 text-center text-muted">
                <p>{words.list.none}</p>
                <Link href={links.bags(locale)} className={boxLink}>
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
