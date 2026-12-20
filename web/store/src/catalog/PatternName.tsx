import type { Locale } from '../i18n/locales';
import { namesOf, type Pattern } from './cards';
import { LocalText } from './LocalText';

/** A pattern's name, its fabric and its colour, each in the language it is in, in the order it is said. */
export function PatternName({ fabric, colour, locale }: Pattern & { locale: Locale }) {
  const [before, after] = namesOf({ fabric, colour }, locale);
  return (
    <>
      <LocalText value={before} locale={locale} /> <LocalText value={after} locale={locale} />
    </>
  );
}
