import type { Metadata } from 'next';
import Link from 'next/link';
import { notFound } from 'next/navigation';
import { cardsBeside, chosenBag } from '../../../../catalog/bag';
import { BagCards } from '../../../../catalog/BagCards';
import { BagChoice } from '../../../../catalog/BagChoice';
import { cardsOf, patternText } from '../../../../catalog/cards';
import { bagIn, catalogIn } from '../../../../catalog/catalog';
import { HowToOrder } from '../../../../catalog/HowToOrder';
import { LocalText } from '../../../../catalog/LocalText';
import { PatternName } from '../../../../catalog/PatternName';
import { PhotoToCome } from '../../../../catalog/PhotoToCome';
import { alternatesFor } from '../../../../i18n/alternates';
import { currentLocale } from '../../../../i18n/current';
import { directionOf } from '../../../../i18n/locales';
import { messagesFor } from '../../../../i18n/messages';
import { fill } from '../../../../i18n/numbers';
import { bagPath, links, patternKey } from '../../../../shell/links';

type Props = PageProps<'/[locale]/bags/[number]'>;

/** How many other bags stand under a bag: one full row, or two of two on a phone. */
const bagsBeside = 4;

const crumb = 'inline-block py-1 transition-colors duration-300 ease-store hover:text-olive';

/** What an address of a bag shows; one whose model the store does not show is the store's "not found". */
async function bagAt({ params, searchParams }: Props) {
  const locale = await currentLocale();
  const { number } = await params;
  const query = await searchParams;
  const catalog = await catalogIn(locale);
  const bag = await bagIn(catalog, locale, number);
  const chosen = bag && chosenBag(bag, query);
  if (!chosen) {
    notFound();
  }
  return { locale, words: messagesFor(locale), catalog, query, bag, chosen };
}

/**
 * One address per model for a search engine: its patterns are the same words again, so each points to
 * it (ADR 0066). A link sent to someone still says the pattern it opens.
 */
export async function generateMetadata(props: Props): Promise<Metadata> {
  const { locale, words, query, bag, chosen } = await bagAt(props);
  const name = bag.name.text;
  return {
    title:
      query[patternKey] === undefined
        ? fill(words.bag.title, { name })
        : `${name} ${patternText(chosen.pattern, locale)}`,
    // The workshop's own words when they are in the page's language; a Persian line under an English
    // title would say nothing to the one it is for.
    description: bag.description?.lang === locale ? bag.description.text : fill(words.bag.description, { name }),
    alternates: alternatesFor(locale, bagPath(bag.number)),
  };
}

/**
 * A bag's page (11.3b, ADR 0066), as drawn in 11.0b, in what the catalog has today: its photo's place
 * beside a column that stays in view, with its name, the workshop's words about it, its patterns and
 * sizes, and how to order it until it can be bought here. Its photos, their zoom and the patterns as
 * circles come with the photos (11.4c); its price and measurements with the place to type them (11.5).
 */
export default async function BagPage(props: Props) {
  const { locale, words, catalog, bag, chosen } = await bagAt(props);
  const { pattern } = chosen;
  const beside = cardsBeside(cardsOf(catalog), bag.number, bagsBeside);
  return (
    <div className="wrap pb-page-end">
      <nav aria-label={words.bag.path} className="py-3 text-caption text-muted">
        <ol className="flex flex-wrap items-center gap-x-2">
          <li>
            <Link href={links.bags(locale)} className={crumb}>
              {words.shell.all}
            </Link>
          </li>
          {bag.group && (
            <li className="flex items-center gap-x-2">
              <span aria-hidden="true">/</span>
              <Link href={links.bags(locale, { group: bag.group.id })} className={crumb}>
                <LocalText value={bag.group.name} locale={locale} />
              </Link>
            </li>
          )}
        </ol>
      </nav>
      <div className="grid grid-cols-[minmax(0,1fr)] items-start gap-x-[clamp(2rem,4.5vw,5rem)] gap-y-7 wide:grid-cols-[minmax(0,1.3fr)_minmax(20rem,1fr)]">
        {/* To the screen's own edges on a phone, as drawn. */}
        <div className="-mx-(--pad) wide:mx-0">
          <PhotoToCome large />
        </div>
        <div className="grid max-w-[32rem] grid-cols-[minmax(0,1fr)] gap-6 wide:sticky wide:top-[calc(var(--header-height)+1.5rem)]">
          <div className="grid gap-[0.2rem]">
            <h1 className="display text-page-title leading-[1.35] text-balance wrap-break-word en:leading-[1.15]">
              <LocalText value={bag.name} locale={locale} />{' '}
              <span className="text-muted">
                <PatternName fabric={pattern.fabric} colour={pattern.colour} locale={locale} />
              </span>
            </h1>
            {bag.group && (
              <p className="text-sm text-muted">
                <LocalText value={bag.group.name} locale={locale} />
              </p>
            )}
          </div>
          {bag.description && (
            // In the lines the workshop typed it in.
            <p
              lang={bag.description.lang}
              dir={directionOf(bag.description.lang)}
              className="text-pretty wrap-break-word whitespace-pre-line text-ink-soft"
            >
              {bag.description.text}
            </p>
          )}
          <BagChoice bag={bag} chosen={chosen} locale={locale} words={words.bag} />
          <HowToOrder
            locale={locale}
            words={words.bag}
            contact={words.shell.contact}
            code={`${bag.number}-${chosen.key}`}
          />
        </div>
      </div>
      {beside.length > 0 && (
        <section aria-labelledby="more" className="pt-page-end">
          <h2
            id="more"
            className="mb-[clamp(1.25rem,2.5vw,2.25rem)] border-t border-hair pt-[1.1rem] text-lg font-medium"
          >
            {words.bag.more}
          </h2>
          <BagCards cards={beside} locale={locale} heading="h3" few />
        </section>
      )}
    </div>
  );
}
