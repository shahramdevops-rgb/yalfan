import type { Metadata } from 'next';
import Link from 'next/link';
import { BagCards } from '../../catalog/BagCards';
import { cardsForHome, cardsOf } from '../../catalog/cards';
import { catalogIn } from '../../catalog/catalog';
import { Chip } from '../../catalog/Chip';
import { LocalText } from '../../catalog/LocalText';
import { alternatesFor } from '../../i18n/alternates';
import { currentLocale } from '../../i18n/current';
import { messagesFor } from '../../i18n/messages';
import { countIn } from '../../i18n/numbers';
import { links } from '../../shell/links';
import { boxLink, textLink } from '../../shell/linkStyles';
import { Workshop } from '../../shell/Workshop';

/** How many cards the first page holds: full rows at two, four and five across. */
const homeCards = 20;

export async function generateMetadata(): Promise<Metadata> {
  return { alternates: alternatesFor(await currentLocale()) };
}

/**
 * The store's first page, as drawn (variant B): the band in the store's colour with the headline and
 * the groups, then the bags, then the workshop's steps. Every bag when there are few, as drawn;
 * otherwise the newest, with the way to the rest, since the workshop's models are many and a phone
 * should not draw them all to open the store. The prints as circles beside the headline come with the
 * photos (11.4), the collections among the bags with the place to type them (11.5).
 */
export default async function HomePage() {
  const locale = await currentLocale();
  const words = messagesFor(locale);
  const catalog = await catalogIn(locale);
  const cards = cardsOf(catalog);
  const more = cards.length > homeCards;
  return (
    <>
      <section className="on-accent">
        <div className="wrap grid justify-items-start gap-[0.8rem] py-[clamp(2rem,5vw,4.25rem)]">
          <h1 className="display text-headline leading-[1.3] text-balance en:font-mark en:leading-[1.05] en:font-medium">
            {words.home.headline}
          </h1>
          <p className="max-w-[34rem] text-ink-soft">{words.home.lead}</p>
          {catalog.groups.length > 0 && (
            <ul aria-label={words.shell.nav} className="mt-2 flex max-w-full flex-wrap gap-[0.45rem]">
              <li>
                <Chip to={{}} locale={locale} onBand>
                  {words.shell.all}
                </Chip>
              </li>
              {catalog.groups.map((group) => (
                <li key={group.id}>
                  <Chip to={{ group: group.id }} locale={locale} onBand>
                    <LocalText value={group.name} locale={locale} />
                  </Chip>
                </li>
              ))}
            </ul>
          )}
        </div>
      </section>
      <section aria-labelledby="bags" className="wrap pt-[clamp(2rem,4vw,3.5rem)]">
        <div className="mb-[clamp(1.25rem,2.5vw,2.25rem)] flex flex-wrap items-baseline justify-between gap-x-4 border-t border-hair pt-[1.1rem]">
          <h2 id="bags" className="text-lg font-medium">
            {more ? words.home.latest : words.shell.all}
          </h2>
          {cards.length > 0 && (
            <p className="flex items-baseline gap-4 text-caption text-muted">
              <span className="whitespace-nowrap">{countIn(locale, words.counts.bags, cards.length)}</span>
              <Link href={links.bags(locale)} className={`${textLink} text-ink`}>
                {more ? words.home.seeAll : words.home.filter}
              </Link>
            </p>
          )}
        </div>
        {cards.length > 0 ? (
          <BagCards cards={cardsForHome(cards, homeCards)} locale={locale} words={words} heading="h3" on="home" />
        ) : (
          <p className="text-ink-soft">{words.list.nothingYet}</p>
        )}
        {more && (
          <div className="mt-[clamp(2.5rem,5vw,4rem)] grid justify-items-center">
            <Link href={links.bags(locale)} className={boxLink}>
              {words.home.seeAllBags}
            </Link>
          </div>
        )}
      </section>
      <Workshop locale={locale} words={words.workshop} next={{ href: links.story(locale), text: words.shell.story }} />
    </>
  );
}
