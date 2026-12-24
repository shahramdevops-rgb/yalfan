import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import type { StoreMeasures } from './catalog';
import { measuresText } from './measures';

interface BagMeasuresProps {
  measures: StoreMeasures;
  locale: Locale;
  words: Messages;
}

/**
 * How large the bag is (task 11.5b, ADR 0081), under the sizes, whose choice changes it in place: a heading
 * in the weight of the choices' above it and one line of words, since it is read once and chooses nothing.
 */
export function BagMeasures({ measures, locale, words }: BagMeasuresProps) {
  return (
    <div className="grid gap-1 text-sm">
      <h2 className="font-semibold text-ink">{words.measures.heading}</h2>
      {/* The line starts with whichever measure was typed first, in English with its capital. */}
      <p className="text-pretty text-ink-soft first-letter:uppercase">{measuresText(measures, locale, words)}</p>
    </div>
  );
}
