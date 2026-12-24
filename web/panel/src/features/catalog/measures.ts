// A bag's measures as the panel types and shows them (task 11.5b, ADR 0081), kept apart from the component
// so they are tested without a browser: whole centimetres, each of the four typed or left empty.
import { toLatinDigits, toPersianDigits } from '@yalfan/shared/format/digits';
import type { components } from '../../shared/api/schema';
import { errorMessage, t, type MessageKey } from '../../shared/i18n/fa';

export type Measures = components['schemas']['MeasuresDetails'];
export type MeasureName = keyof Measures;

/** The four, in the order they are typed and read. */
export const measureNames = ['width', 'height', 'depth', 'strap'] as const satisfies readonly MeasureName[];

export const measureLabels: Record<MeasureName, MessageKey> = {
  width: 'measures.width',
  height: 'measures.height',
  depth: 'measures.depth',
  strap: 'measures.strap',
};

/** The most the API takes (`BagMeasures.MaxCentimetres`). */
const most = 300;

/** «پهنا ۴۰، بلندی ۳۲، عمق ۱۲ سانتی‌متر», only what is typed; null when nothing is. */
export function measuresText(measures: Measures): string | null {
  const typed = measureNames.flatMap((name) => {
    const value = measures[name];
    return value === null
      ? []
      : [t('measures.each', { name: t(measureLabels[name]), value: toPersianDigits(String(value)) })];
  });
  return typed.length === 0 ? null : t('measures.text', { measures: typed.join('، ') });
}

/** The four boxes as typed: Latin digits, '' when empty. */
export type TypedMeasures = Record<MeasureName, string>;

export const typedFrom = (measures: Measures): TypedMeasures => ({
  width: textOf(measures.width),
  height: textOf(measures.height),
  depth: textOf(measures.depth),
  strap: textOf(measures.strap),
});

const textOf = (value: number | null) => (value === null ? '' : String(value));

/**
 * What a box keeps of what is typed: digits, and a decimal's mark, on whichever key it was typed. The mark
 * is kept to be refused with a sentence: dropped, as other boxes drop it, «۱۲٫۵» would quietly become ۱۲۵.
 */
export const typedMeasure = (text: string) =>
  toLatinDigits(text)
    .replace(/[.,،/]/g, '٫')
    .replace(/[^0-9٫]/g, '')
    .slice(0, 5);

export type MeasureErrors = Partial<Record<MeasureName, string>>;

/** What is typed, read: the measures to send, or what is wrong with each box. */
export function readMeasures(typed: TypedMeasures): { measures: Measures; errors?: never } | { errors: MeasureErrors } {
  const errors: MeasureErrors = {};
  const read = (name: MeasureName): number | null => {
    const text = typed[name];
    if (text === '') {
      return null;
    }

    if (text.includes('٫')) {
      errors[name] = t('measures.form.whole');
    } else if (Number(text) < 1 || Number(text) > most) {
      errors[name] = errorMessage('catalog.measure_out_of_range');
    }

    return Number(text);
  };

  const measures = { width: read('width'), height: read('height'), depth: read('depth'), strap: read('strap') };
  return Object.keys(errors).length > 0 ? { errors } : { measures };
}

export const sameMeasures = (one: Measures, other: Measures) => measureNames.every((name) => one[name] === other[name]);
