import { describe, expect, it } from 'vitest';
import { errorMessage, t } from '../../shared/i18n/fa';
import { measuresText, readMeasures, sameMeasures, typedFrom, typedMeasure, type Measures } from './measures';

const none: Measures = { width: null, height: null, depth: null, strap: null };

describe('measuresText', () => {
  it('names each measure typed, in one order, and leaves out the rest', () => {
    expect(measuresText({ width: 40, height: 32, depth: 12, strap: 110 })).toBe(
      'پهنا ۴۰، بلندی ۳۲، عمق ۱۲، بند ۱۱۰ سانتی‌متر',
    );
    expect(measuresText({ ...none, strap: 110, width: 40 })).toBe('پهنا ۴۰، بند ۱۱۰ سانتی‌متر');
  });

  it('is nothing when none is typed', () => {
    expect(measuresText(none)).toBeNull();
  });
});

describe('typedMeasure', () => {
  it('keeps digits of any keyboard and nothing else', () => {
    expect(typedMeasure('۴۰ سانت')).toBe('40');
    expect(typedMeasure('٣٢')).toBe('32');
  });

  it('keeps a decimal mark, whichever key it was typed on, so ۱۲٫۵ never becomes ۱۲۵', () => {
    expect(['۱۲٫۵', '12.5', '۱۲/۵', '12,5', '۱۲،۵'].map(typedMeasure)).toEqual(Array(5).fill('12٫5'));
  });
});

describe('readMeasures', () => {
  it('reads an empty box as not known, and what was saved back as it was', () => {
    expect(readMeasures(typedFrom(none))).toEqual({ measures: none });
    const measures = { width: 40, height: 32, depth: null, strap: 110 };
    expect(readMeasures(typedFrom(measures))).toEqual({ measures });
  });

  it('refuses a fraction, nothing and too much, each at its own box', () => {
    expect(readMeasures({ width: '12٫5', height: '0', depth: '301', strap: '300' })).toEqual({
      errors: {
        width: t('measures.form.whole'),
        height: errorMessage('catalog.measure_out_of_range'),
        depth: errorMessage('catalog.measure_out_of_range'),
      },
    });
  });
});

describe('sameMeasures', () => {
  it('compares all four', () => {
    expect(sameMeasures(none, { ...none })).toBe(true);
    expect(sameMeasures(none, { ...none, strap: 110 })).toBe(false);
  });
});
