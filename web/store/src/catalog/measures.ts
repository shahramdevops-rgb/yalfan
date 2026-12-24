import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { fill, numberIn } from '../i18n/numbers';
import type { ChosenBag } from './bag';
import type { StoreBag, StoreMeasures } from './catalog';

/** In the order they are read: the bag's own three, then its strap. */
const order = ['width', 'height', 'depth', 'strap'] as const;

/** How large the bag chosen is: its size's when the model has sizes, else the model's own (ADR 0081). */
export const measuresOf = (bag: StoreBag, { size }: ChosenBag): StoreMeasures | null =>
  size ? size.option.measures : bag.measures;

/**
 * «پهنا ۴۰، بلندی ۳۲، عمق ۱۲ سانتی‌متر», each measure by its name rather than «۴۰ × ۳۲ × ۱۲», which leaves
 * a buyer to guess which is which; only those the workshop has typed. A name and its number never part at a
 * line's end.
 */
export function measuresText(measures: StoreMeasures, locale: Locale, words: Messages): string {
  const typed = order.flatMap((name) => {
    const value = measures[name];
    return value === null ? [] : [fill(words.measures[name], { n: numberIn(locale, value) }).replaceAll(' ', '\u00A0')];
  });
  return fill(words.measures.unit, { measures: typed.join(words.join.between) });
}
