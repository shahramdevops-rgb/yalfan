import type { ReactNode } from 'react';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { links } from '../shell/links';
import { withPattern, type ChosenBag } from './bag';
import type { StoreBag } from './catalog';
import { ChoiceLink } from './Chip';
import { LocalText } from './LocalText';
import { PatternName } from './PatternName';

interface BagChoiceProps {
  bag: StoreBag;
  chosen: ChosenBag;
  locale: Locale;
  words: Messages['bag'];
}

/**
 * The model's patterns, then the sizes the chosen one is made in, all in view. A pattern by its name
 * until the photos come: the drawing's circles are cut from each bag's own photo (11.4c). What leaves
 * no choice, the only pattern or the only size, is not offered as one: the heading has named the
 * pattern, and the size is said in words. Another pattern keeps the size when it is made in it, and no
 * size it is not made in is offered, so no choice leads to a bag the workshop does not sew.
 */
export function BagChoice({ bag, chosen, locale, words }: BagChoiceProps) {
  const { pattern, sizes, size } = chosen;
  const to = (key: number) => links.bag(locale, bag.number, key);
  return (
    <>
      {bag.patterns.length > 1 && (
        <Choices label={words.pattern}>
          {bag.patterns.map((each) => (
            <ChoiceLink
              key={each.key}
              href={to(withPattern(bag, chosen, each).key)}
              chosen={each.key === pattern.key}
              stay
              replace
            >
              <PatternName fabric={each.fabric} colour={each.colour} locale={locale} />
            </ChoiceLink>
          ))}
        </Choices>
      )}
      {sizes.length > 1 && (
        <Choices label={words.size}>
          {sizes.map((each) => (
            <ChoiceLink key={each.key} href={to(each.key)} chosen={each.key === size?.key} stay replace>
              <LocalText value={each.option.name} locale={locale} />
            </ChoiceLink>
          ))}
        </Choices>
      )}
      {sizes.length === 1 && size && (
        <p className="text-sm text-ink-soft">
          {words.size}: <LocalText value={size.option.name} locale={locale} />
        </p>
      )}
    </>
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
