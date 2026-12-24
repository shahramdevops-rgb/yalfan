import { describe, expect, it } from 'vitest';
import { messagesFor } from '../i18n/messages';
import type { ChosenBag } from './bag';
import type { StoreBag, StoreMeasures } from './catalog';
import { measuresOf, measuresText } from './measures';

const all: StoreMeasures = { width: 40, height: 32, depth: 12, strap: 110 };

/** As a reader sees it: the spaces that hold a name to its number are spaces. */
const read = (measures: StoreMeasures, locale: 'fa' | 'ar' | 'en') =>
  measuresText(measures, locale, messagesFor(locale)).replaceAll('\u00A0', ' ');

describe('measuresText', () => {
  it('names each measure in the page’s language and digits, the unit once at the end', () => {
    expect(read(all, 'fa')).toBe('پهنا ۴۰، بلندی ۳۲، عمق ۱۲، بند ۱۱۰ سانتی‌متر');
    expect(read(all, 'ar')).toBe('العرض ٤٠ والارتفاع ٣٢ والعمق ١٢ والحزام ١١٠ سم');
    expect(read(all, 'en')).toBe('width 40, height 32, depth 12, strap 110 cm');
  });

  it('says only what was typed', () => {
    expect(read({ ...all, depth: null, strap: null }, 'fa')).toBe('پهنا ۴۰، بلندی ۳۲ سانتی‌متر');
    expect(read({ width: null, height: null, depth: null, strap: 110 }, 'en')).toBe('strap 110 cm');
  });

  it('breaks a line between measures, never between a name, its number and the unit', () => {
    expect(measuresText(all, 'fa', messagesFor('fa')).split(' ')).toHaveLength(4);
  });
});

describe('measuresOf', () => {
  const bag = { measures: null } as StoreBag;
  const chosen = (measures: StoreMeasures | null) =>
    ({ size: { option: { measures }, place: 1 } }) as unknown as ChosenBag;

  it('is the chosen size’s, or the model’s own when it has no sizes', () => {
    expect(measuresOf(bag, chosen(all))).toEqual(all);
    expect(measuresOf({ ...bag, measures: all }, { size: null } as unknown as ChosenBag)).toEqual(all);
    expect(measuresOf(bag, chosen(null))).toBeNull();
  });
});
