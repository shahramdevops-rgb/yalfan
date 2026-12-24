import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { fill, numberIn } from '../i18n/numbers';
import type { CardPrice } from './cards';

interface PriceProps {
  /** The amount in Rial, or `'ask'` for a bag whose price is asked of the workshop. */
  price: Exclude<CardPrice, null>;
  locale: Locale;
  words: Messages['price'];
  /** On the bag's own page, as drawn: larger and bolder than on a card. */
  large?: boolean;
}

/**
 * A bag's price as drawn in the second look (11.0c): the Rial figure alone, with no words under it (ADR 0002
 * point 9), never broken over two lines. One not typed yet says to ask, in the quiet of a caption, so the
 * eye finds the prices there are (ADR 0079). Its figures in their own widths and not the drawing's equal
 * ones: no column lines them up, and a Persian zero made as wide as the rest stands apart from its number.
 */
export function Price({ price, locale, words, large = false }: PriceProps) {
  if (price === 'ask') {
    return <p className={`text-muted ${large ? 'text-base' : 'text-caption'}`}>{words.ask}</p>;
  }
  return (
    <p
      className={`whitespace-nowrap text-olive ${large ? 'text-[1.35rem] leading-[1.4] font-bold' : 'text-[0.95rem] font-semibold'}`}
    >
      {fill(words.amount, { n: numberIn(locale, price) })}
    </p>
  );
}
