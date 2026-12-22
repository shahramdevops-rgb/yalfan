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

interface BagChoiceProps {
  bag: StoreBag;
  chosen: ChosenBag;
  locale: Locale;
  words: Messages;
}

/**
 * The model's bags, then its sizes, all in view (task 11.4i). A bag by a small circle of its own photo
 * and its fabric and colours, as the drawing's circles; by its number in the model when neither is known,
 * or when two have the same words, so no two choices read alike. Every bag is made in every size of the
 * model, so another bag keeps the size chosen. What leaves no choice, the only bag or the only size, is
 * not offered as one: the heading has named the bag, and the size is said in words.
 */
export function BagChoice({ bag, chosen, locale, words }: BagChoiceProps) {
  const { pattern, size } = chosen;
  const texts = bag.patterns.map((each) => patternText(each, locale, words));
  const repeated = (text: string) => texts.filter((each) => each === text).length > 1;
  return (
    <>
      {bag.patterns.length > 1 && (
        <Choices label={words.bag.pattern}>
          {bag.patterns.map((each, index) => {
            const text = texts[index] ?? '';
            const number = numberIn(locale, each.key);
            return (
              <ChoiceLink
                key={each.key}
                href={links.bag(locale, bag.number, each.key, size?.place)}
                chosen={each.key === pattern.key}
                picture={<Circle pattern={each} />}
                stay
                replace
              >
                {text === '' ? (
                  fill(words.bag.patternNumber, { n: number })
                ) : (
                  <>
                    <PatternName pattern={each} locale={locale} words={words} />
                    {repeated(text) && ` ${number}`}
                  </>
                )}
              </ChoiceLink>
            );
          })}
        </Choices>
      )}
      {bag.sizes.length > 1 && (
        <Choices label={words.bag.size}>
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

/** A bag's circle: a square from the middle of its main photo, near enough to its cloth (as a card's). */
function Circle({ pattern }: { pattern: StorePattern }) {
  const [photo] = pattern.photos;
  return (
    <span aria-hidden="true" className="relative size-7 flex-none overflow-hidden rounded-full bg-tint">
      {photo && <ClothPhoto photo={photo} className="block size-full origin-[50%_60%] scale-[2.4] object-cover" />}
    </span>
  );
}

function Choices({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div role="group" aria-label={label} className="grid gap-[0.7rem]">
      <p aria-hidden="true" className="text-sm text-ink-soft">
        {label}
      </p>
      <div className="flex flex-wrap gap-[0.45rem]">{children}</div>
    </div>
  );
}
