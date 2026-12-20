import type { Locale } from '../i18n/locales';
import type { BagCard } from './cards';
import { LocalText } from './LocalText';

/**
 * A pattern's name, its fabric and its colour as the language says them together: «جیر قهوه‌ای» in
 * Persian and Arabic, the colour after the cloth; «Brown suede» in English, the colour before it.
 */
export function PatternName({ fabric, colour, locale }: Pick<BagCard, 'fabric' | 'colour'> & { locale: Locale }) {
  const [before, after] = locale === 'en' ? [colour, fabric] : [fabric, colour];
  return (
    <>
      <LocalText value={before.name} locale={locale} /> <LocalText value={after.name} locale={locale} />
    </>
  );
}
