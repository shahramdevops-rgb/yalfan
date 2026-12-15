import { directionOf, type Locale } from '../i18n/locales';
import type { StoreText } from './catalog';

interface LocalTextProps {
  value: StoreText;
  /** The page's language. */
  locale: Locale;
}

/**
 * A catalog text in the language it really is in (ADR 0060 point 13): a name with no English row yet
 * is Persian on an English page, so it is marked as Persian, read by a screen reader as Persian and
 * set right to left inside the English line.
 */
export function LocalText({ value, locale }: LocalTextProps) {
  if (value.lang === locale) {
    return value.text;
  }
  return (
    <span lang={value.lang} dir={directionOf(value.lang)}>
      {value.text}
    </span>
  );
}
