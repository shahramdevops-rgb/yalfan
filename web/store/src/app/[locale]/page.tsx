import type { Metadata } from 'next';
import { BagCards } from '../../catalog/BagCards';
import { cardsOf } from '../../catalog/cards';
import { catalogIn } from '../../catalog/catalog';
import { homeCards, newestFor, printsForHome, topPhotoOf } from '../../catalog/home';
import { HomeGroups } from '../../catalog/HomeGroups';
import { HomePrints } from '../../catalog/HomePrints';
import { HomeTop } from '../../catalog/HomeTop';
import { alternatesFor } from '../../i18n/alternates';
import { currentLocale } from '../../i18n/current';
import { messagesFor } from '../../i18n/messages';
import { sharedAs } from '../../seo/share';
import { links } from '../../shell/links';
import { SectionHead } from '../../shell/SectionHead';
import { Workshop } from '../../shell/Workshop';

/** Shared with the photo at its top, the workshop's own when it has put one there (ADR 0088). */
export async function generateMetadata(): Promise<Metadata> {
  const locale = await currentLocale();
  const catalog = await catalogIn(locale);
  const top = topPhotoOf(catalog, cardsOf(catalog));
  return {
    alternates: alternatesFor(locale),
    ...(top && { openGraph: sharedAs(locale, messagesFor(locale), top.photo) }),
  };
}

/**
 * The store's first page in the second look (task 11.4h, docs/design/store.md): the headline beside one tall
 * photo, the groups, the newest bags, the workshop's steps, the prints. Every photo is a bag's own until the
 * workshop puts its own in that place (ADR 0087), so no part waits for a photo; a part with nothing to show
 * or to choose is left out.
 */
export default async function HomePage() {
  const locale = await currentLocale();
  const words = messagesFor(locale);
  const catalog = await catalogIn(locale);
  const cards = cardsOf(catalog);
  const top = topPhotoOf(catalog, cards);
  const topCard = top?.card ?? null;
  const more = cards.length > homeCards;
  return (
    <div className="pb-page-end">
      <HomeTop top={top} alone={more} locale={locale} words={words} />
      <HomeGroups catalog={catalog} cards={cards} top={topCard} locale={locale} words={words} />
      <section aria-labelledby="bags" className="wrap pt-page-end">
        <SectionHead
          id="bags"
          next={
            cards.length > 0
              ? { href: links.bags(locale), text: more ? words.home.seeAll : words.home.filter }
              : undefined
          }
        >
          {more ? words.home.latest : words.shell.all}
        </SectionHead>
        {cards.length > 0 ? (
          <BagCards cards={newestFor(cards, topCard)} locale={locale} words={words} heading="h3" on="home" />
        ) : (
          <p className="text-ink-soft">{words.list.nothingYet}</p>
        )}
      </section>
      <Workshop
        locale={locale}
        words={words.workshop}
        photos={catalog.page}
        next={{ href: links.story(locale), text: words.shell.story }}
      />
      <HomePrints prints={printsForHome(catalog, cards)} locale={locale} words={words} />
    </div>
  );
}
