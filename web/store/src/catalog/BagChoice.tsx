import Link from 'next/link';
import type { ReactNode } from 'react';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { fill, numberIn } from '../i18n/numbers';
import { links } from '../shell/links';
import type { ChosenBag } from './bag';
import { ClothPhoto } from './BagPhoto';
import { patternText } from './cards';
import type { StoreBag, StorePattern } from './catalog';
import { ChoiceLink } from './Chip';
import { LocalText } from './LocalText';
import { PatternName } from './PatternName';
import { Pending } from './Pending';

interface BagChoiceProps {
  bag: StoreBag;
  chosen: ChosenBag;
  locale: Locale;
  words: Messages;
}

/**
 * The model's bags, then its sizes, all in view. Its bags as squares, as drawn in the second look (task
 * 11.4f): each its own first photo, whole, so choosing one brings that bag's photos, and the chosen one's
 * fabric and colours (task 11.4i) beside the heading; a square's words are for a screen reader. A bag by
 * its number in the model when neither is known, or when two have the same words, so no two choices read
 * alike. Every bag is made in every size of the model, so another bag keeps the size chosen. What leaves
 * no choice, the only bag or the only size, is not offered as one: the heading has named the bag, and the
 * size is said in words.
 */
export function BagChoice({ bag, chosen, locale, words }: BagChoiceProps) {
  const { pattern, size } = chosen;
  const texts = bag.patterns.map((each) => patternText(each, locale, words));
  const repeated = (text: string) => texts.filter((each) => each === text).length > 1;
  // Its fabric in the language it is written in (PatternName), which may not be the page's.
  const nameOf = (each: StorePattern, index: number) => {
    const text = texts[index] ?? '';
    const number = numberIn(locale, each.key);
    return text === '' ? (
      fill(words.bag.patternNumber, { n: number })
    ) : (
      <>
        <PatternName pattern={each} locale={locale} words={words} />
        {repeated(text) && ` ${number}`}
      </>
    );
  };
  return (
    <>
      {bag.patterns.length > 1 && (
        <Choices label={words.bag.pattern} chosen={nameOf(pattern, bag.patterns.indexOf(pattern))}>
          <div className="grid grid-cols-5 gap-[0.6rem] wide:grid-cols-6">
            {bag.patterns.map((each, index) => (
              <Square
                key={each.key}
                href={links.bag(locale, bag.number, each.key, size?.place)}
                chosen={each.key === pattern.key}
                pattern={each}
              >
                {nameOf(each, index)}
                {each.isSoldOut && `${words.join.between}${words.bag.soldOutShort}`}
              </Square>
            ))}
          </div>
        </Choices>
      )}
      {bag.sizes.length > 1 && (
        <Choices label={words.bag.size}>
          <div className="flex flex-wrap gap-[0.45rem]">
            {bag.sizes.map((each, index) => (
              <ChoiceLink
                key={each.id}
                href={links.bag(locale, bag.number, pattern.key, index + 1)}
                chosen={index + 1 === size?.place}
                stay
                replace
              >
                <LocalText value={each.name} locale={locale} />
              </ChoiceLink>
            ))}
          </div>
        </Choices>
      )}
      {bag.sizes.length === 1 && size && (
        <p className="text-sm text-ink-soft">
          {words.bag.size}: <LocalText value={size.option.name} locale={locale} />
        </p>
      )}
    </>
  );
}

interface SquareProps {
  href: string;
  chosen: boolean;
  pattern: StorePattern;
  /** Its words, read by a screen reader: the eye has the photo, and the chosen one's beside the heading. */
  children: ReactNode;
}

/**
 * A bag of the model as a square of its first photo, a link like every choice of the store (Chip.tsx), so
 * it works with no script and can be sent: it takes the place of the address before it, and the page stays
 * where it is. The chosen one is edged in olive, at 3 to 1 at least on the cream (the drawing's gold is 2.5
 * to 1), and twice as thick as the others' hairline, so it is told by more than colour; its photo keeps its
 * size, the edge taking the room of the gap inside it. Fainter while its photos are on their way. One sold out is
 * faint with a line through it (task 11.7b), and opens as the others do.
 */
function Square({ href, chosen, pattern, children }: SquareProps) {
  const [photo] = pattern.photos;
  return (
    <Link
      href={href}
      prefetch={false}
      scroll={false}
      replace
      aria-current={chosen ? 'true' : undefined}
      className={`aspect-square overflow-hidden rounded-thumb bg-canvas transition-colors duration-300 ease-store ${chosen ? 'border-2 border-olive p-0.5' : 'border border-hair p-[3px] hover:border-hair-strong'}`}
    >
      <Pending>
        <span className="relative block size-full overflow-hidden rounded-[0.3rem] bg-tint">
          {photo && (
            <ClothPhoto
              photo={photo}
              className={`block size-full object-cover ${pattern.isSoldOut ? 'opacity-45' : ''}`}
            />
          )}
          {pattern.isSoldOut && (
            <svg
              viewBox="0 0 100 100"
              preserveAspectRatio="none"
              aria-hidden="true"
              className="absolute inset-0 size-full stroke-ink/60"
            >
              <path d="M0 100L100 0" vectorEffect="non-scaling-stroke" />
            </svg>
          )}
        </span>
        <span className="sr-only">{children}</span>
      </Pending>
    </Link>
  );
}

interface ChoicesProps {
  label: string;
  /** What is chosen, said at the other end of the heading's line, as drawn. */
  chosen?: ReactNode;
  children: ReactNode;
}

function Choices({ label, chosen, children }: ChoicesProps) {
  return (
    <div role="group" aria-label={label} className="grid gap-[0.7rem]">
      <p aria-hidden="true" className="flex flex-wrap justify-between gap-x-4 text-sm">
        <span className="font-semibold text-ink">{label}</span>
        {chosen && <span className="text-muted">{chosen}</span>}
      </p>
      {children}
    </div>
  );
}
