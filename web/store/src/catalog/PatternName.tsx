import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { namesOf, upperFirst, type Pattern } from './cards';
import { LocalText } from './LocalText';

/**
 * A bag's fabric and colours (task 11.4i), in the order the language says them: the fabric in the
 * language it is written in, the colours in the page's words. Nothing when neither is known.
 */
export function PatternName({ pattern, locale, words }: { pattern: Pattern; locale: Locale; words: Messages }) {
  const names = namesOf(pattern, locale, words);
  if (!names) {
    return null;
  }
  const fabric = names.fabric && <LocalText value={names.fabric} locale={locale} />;
  if (names.colours === '') {
    return fabric;
  }
  return names.coloursFirst ? (
    <>
      {upperFirst(names.colours)}
      {fabric && <> {fabric}</>}
    </>
  ) : (
    <>
      {fabric && <>{fabric} </>}
      {names.colours}
    </>
  );
}
