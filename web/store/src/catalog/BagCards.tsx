import Link from 'next/link';
import { ViewTransition } from 'react';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { numberIn } from '../i18n/numbers';
import { links } from '../shell/links';
import { BagPhoto, ClothPhoto, HoverPhoto } from './BagPhoto';
import type { BagCard, Cloth } from './cards';
import { LocalText } from './LocalText';
import { NoPhoto } from './NoPhoto';
import { PatternName } from './PatternName';
import { cardSizes, rowSizes } from './photos';
import { Price } from './Price';
import { growsWhenOpened, photoName, type CardsOn } from './transitions';

interface BagCardsProps {
  cards: readonly BagCard[];
  locale: Locale;
  words: Messages;
  /** The level of each card's name, one under the heading the cards stand beneath. */
  heading: 'h2' | 'h3';
  /** One row of four, or two of two on a phone, rather than a whole list. */
  few?: boolean;
  /** How many of the first cards are in view as the page opens, their photos asked for at once. */
  eager?: number;
  /**
   * The page they are on, by which each photo grows into its bag's page when its card is opened
   * (transitions.ts). None beside a bag: those cards are on the page a card opens, and named there too,
   * the list's cards of the same bags would fly down to them.
   */
  on?: CardsOn;
}

/** Circles a card shows before the rest is a number, as drawn. */
const clothsShown = 3;

/**
 * The bags in an even grid, one card per bag of a model, as drawn in the second look (11.0c, ADR 0068): the
 * photo in its 4:5 frame, its second under the pointer, then the model, its fabric when the workshop has
 * said it (task 11.4i), its price (task 11.5), and the model's other bags as small circles. The first
 * page's, the list's and those beside a bag.
 */
export function BagCards({ cards, locale, words, heading: Heading, few = false, eager = 0, on }: BagCardsProps) {
  const sizes = few ? rowSizes : cardSizes;
  return (
    <ul className={few ? 'bag-row' : 'bag-grid'}>
      {cards.map((card, place) => {
        const [main, second] = card.photos;
        return (
          <li key={`${card.number}-${card.key}`} className="group relative flex min-w-0 flex-col gap-[0.95rem]">
            {/* Its photo grows into the bag's page when the card is opened, as one thing moving and not two
                swapped (the brief's View Transitions): its frame with its corners, the same name on both. */}
            <ViewTransition name={on && photoName(on, card.number, card.key)} {...growsWhenOpened}>
              <div className="relative aspect-[4/5] overflow-hidden rounded-card bg-tint">
                {main ? (
                  // The photo comes a little closer under the pointer, or when the card has the keyboard's
                  // focus, which sees what a mouse sees; the second one shows over it.
                  <div className="absolute inset-0 transition-transform duration-550 ease-store group-hover:scale-[1.04] group-has-focus-visible:scale-[1.04]">
                    {/* The card's link names the bag, so its photo says nothing more. */}
                    <BagPhoto
                      photo={main}
                      sizes={sizes}
                      alt=""
                      eager={place < eager}
                      className="block size-full object-cover"
                    />
                    {second && (
                      <HoverPhoto
                        photo={second}
                        sizes={sizes}
                        className="absolute inset-0 size-full object-cover opacity-0 transition-opacity duration-550 ease-store group-hover:opacity-100 group-has-focus-visible:opacity-100"
                      />
                    )}
                  </div>
                ) : (
                  <NoPhoto />
                )}
              </div>
            </ViewTransition>
            <div className="grid gap-[0.35rem]">
              <Heading className="break-words">
                {/* One link for the whole card: its `after` covers the photo too, so a card is one stop of
                    the keyboard and is read once. Not fetched ahead: a page holds tens of them. */}
                <Link
                  href={links.bag(locale, card.number, card.key)}
                  prefetch={false}
                  className="grid gap-[0.35rem] outline-none after:absolute after:inset-0 after:rounded-card after:content-[''] focus-visible:after:outline-2 focus-visible:after:outline-offset-3 focus-visible:after:outline-olive"
                >
                  <span className="leading-[1.4] font-semibold transition-colors duration-200 group-hover:text-olive">
                    <LocalText value={card.name} locale={locale} />
                  </span>
                  {/* Its fabric alone, as the eye reads it: its colours are in its photo. The link's name
                      has them too, so a screen reader tells a model's bags apart as the eye does. */}
                  {card.fabric && (
                    <span aria-hidden="true" className="text-caption font-normal text-muted">
                      <LocalText value={card.fabric.name} locale={locale} />
                    </span>
                  )}
                  <span className="sr-only">
                    {' '}
                    <PatternName pattern={card} locale={locale} words={words} />
                  </span>
                </Link>
              </Heading>
              {/* As drawn: at the two ends of one line, and on a phone the price on a line of its own. */}
              <div className="flex flex-col items-start justify-between gap-x-2 gap-y-[0.35rem] wide:flex-row wide:items-center">
                {/* In place of its price: what it cost says nothing of a bag nobody can buy. */}
                {card.soldOut ? (
                  <p className="text-caption leading-[1.9] font-medium text-ink-soft">{words.bag.soldOutShort}</p>
                ) : (
                  card.price !== null && <Price price={card.price} locale={locale} words={words.price} />
                )}
                <Cloths cloths={card.cloths} locale={locale} />
              </div>
            </div>
          </li>
        );
      })}
    </ul>
  );
}

/**
 * The cloths a model is made in, three as small circles and then how many more, as drawn: seen at a
 * glance that the bag comes in others, read by no one, since the card's link names its own and the
 * bag's page offers each. None for a model made in one cloth, whose circle would only repeat the photo.
 */
function Cloths({ cloths, locale }: { cloths: readonly Cloth[]; locale: Locale }) {
  if (cloths.length < 2) {
    return null;
  }
  const more = cloths.length - clothsShown;
  return (
    <div aria-hidden="true" className="mt-[0.15rem] flex items-center gap-[0.35rem]">
      {cloths.slice(0, clothsShown).map((cloth) => (
        <span
          key={cloth.key}
          className="relative size-4 flex-none overflow-hidden rounded-full border border-hair-strong bg-tint"
        >
          {cloth.photo && (
            <ClothPhoto photo={cloth.photo} className="block size-full origin-[50%_60%] scale-[2.4] object-cover" />
          )}
        </span>
      ))}
      {more > 0 && (
        <span dir="ltr" className="text-xs text-muted tabular-nums">
          +{numberIn(locale, more)}
        </span>
      )}
    </div>
  );
}
