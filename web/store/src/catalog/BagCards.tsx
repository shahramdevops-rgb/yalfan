import Link from 'next/link';
import type { Locale } from '../i18n/locales';
import { links } from '../shell/links';
import type { BagCard } from './cards';
import { LocalText } from './LocalText';
import { PatternName } from './PatternName';

interface BagCardsProps {
  cards: readonly BagCard[];
  locale: Locale;
  /** The level of each card's name, one under the heading the cards stand beneath. */
  heading: 'h2' | 'h3';
}

/** The bags in rows, one card per pattern, as drawn (variant B): the first page's and the list's. */
export function BagCards({ cards, locale, heading: Heading }: BagCardsProps) {
  return (
    <ul className="bag-grid">
      {cards.map((card) => (
        <li key={`${card.number}-${card.key}`} className="relative flex min-w-0 flex-col gap-[0.6rem]">
          <PhotoToCome />
          <div className="grid gap-[0.1rem] px-[0.1rem]">
            <Heading className="text-sm font-medium break-words">
              {/* One link for the whole card: its `after` covers the photo too, so a card is one stop of
                  the keyboard and is read once. Not fetched ahead: a page holds tens of them. */}
              <Link
                href={links.bag(locale, card.number, card.key)}
                prefetch={false}
                className="transition-colors duration-300 ease-store outline-none after:absolute after:inset-0 after:content-[''] hover:text-olive focus-visible:after:outline-2 focus-visible:after:outline-offset-3 focus-visible:after:outline-olive"
              >
                <LocalText value={card.name} locale={locale} />{' '}
                <span className="font-normal text-muted">
                  <PatternName fabric={card.fabric} colour={card.colour} locale={locale} />
                </span>
              </Link>
            </Heading>
            {card.group && (
              <p className="text-caption text-muted">
                <LocalText value={card.group.name} locale={locale} />
              </p>
            )}
          </div>
        </li>
      ))}
    </ul>
  );
}

/**
 * Where a bag's photo goes, in the 4:5 frame every photo of the store has, so nothing moves when one
 * comes (the brief). Until the workshop has put one in (11.4, 11.4b), the frame carries the small
 * label sewn on every Yalfan bag, rather than a grey box or a drawing of some other bag.
 */
function PhotoToCome() {
  return (
    <div aria-hidden="true" className="grid aspect-[4/5] place-items-center bg-canvas-deep">
      <span
        dir="ltr"
        translate="no"
        className="rounded-[3px] border border-gold p-[3px] font-mark text-lg leading-none font-semibold text-olive-deep"
      >
        <span className="block rounded-[1px] border border-dashed border-gold px-3 pt-1 pb-[0.4rem]">Yalfan</span>
      </span>
    </div>
  );
}
