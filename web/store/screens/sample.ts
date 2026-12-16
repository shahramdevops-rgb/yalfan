import type { components } from '../src/shared/api/schema';

// The catalog the stand-in API answers with (ADR 0063), typed by the store's contract, so a change of
// the API it no longer fits fails the store's build. Made up: the three groups are the drawing's
// (docs/design/store.md), never a model or a name of the workshop's. The pages the shell draws show
// only the groups; the bags come with the lists (11.3), and their sample with them.

type StoreCatalog = components['schemas']['StoreCatalog'];
type Locale = components['schemas']['Locale'];
type StoreText = components['schemas']['StoreText'];

const hand = '0b9d5c1e-4a2f-4c3e-9b1a-2f6d8e0c7a11';
const shoulder = '1c8e6d2f-5b3a-4d4f-8c2b-3a7e9f1d8b22';
const backpack = '2d7f5e3a-6c4b-4e5a-9d3c-4b8f0a2e9c33';

/** A text in the language asked, or in Persian where the workshop has not typed that language yet. */
function text(locale: Locale, fa: string, own: Partial<Record<Locale, string>>): StoreText {
  const translated = own[locale];
  return translated === undefined ? { text: fa, lang: 'fa' } : { text: translated, lang: locale };
}

function catalogIn(locale: Locale): StoreCatalog {
  return {
    groups: [
      { id: hand, name: text(locale, 'کیف دستی', { fa: 'کیف دستی', ar: 'حقائب اليد', en: 'Handbags' }) },
      { id: shoulder, name: text(locale, 'کیف دوشی', { fa: 'کیف دوشی', ar: 'حقائب الكتف', en: 'Shoulder bags' }) },
      // No English yet: the English pages show it in Persian, marked as Persian (ADR 0060 point 13).
      { id: backpack, name: text(locale, 'کوله‌پشتی', { fa: 'کوله‌پشتی', ar: 'حقائب الظهر' }) },
    ],
    fabrics: [],
    colours: [],
    bags: [],
  };
}

/** The catalog of each of the store's languages. */
export const catalogs: Record<Locale, StoreCatalog> = {
  fa: catalogIn('fa'),
  ar: catalogIn('ar'),
  en: catalogIn('en'),
};
