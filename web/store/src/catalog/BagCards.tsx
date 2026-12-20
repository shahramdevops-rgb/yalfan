import Link from 'next/link';
import type { Locale } from '../i18n/locales';
import { links } from '../shell/links';
import type { BagCard } from './cards';
import { LocalText } from './LocalText';
import { PatternName } from './PatternName';
import { PhotoToCome } from './PhotoToCome';

interface BagCardsProps {
  cards: readonly BagCard[];
  locale: Locale;
  /** The level of each card's name, one under the heading the cards stand beneath. */
  heading: 'h2' | 'h3';
  /** One row of four, or two of two on a phone, rather than a whole list. */
  few?: boolean;
}

/** The bags in rows, one card per pattern, as drawn (variant B): the first page's, the list's and those beside a bag. */
export function BagCards({ cards, locale, heading: Heading, few = false }: BagCardsProps) {
  return (
    <ul className={few ? 'bag-row' : 'bag-grid'}>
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
