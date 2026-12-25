import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import type { Choice } from './choice';
import { LocalText } from './LocalText';
import { titleParts } from './titles';

/**
 * A list's heading, the words of its title (titles.ts), with a group's or a print's name marked with the
 * language it is written in when that is not the page's.
 */
export function ListTitle({ choice, locale, words }: { choice: Choice; locale: Locale; words: Messages }) {
  const { before, name, after } = titleParts(choice, words);
  return (
    <>
      {before}
      {name && <LocalText value={name} locale={locale} />}
      {after}
    </>
  );
}
