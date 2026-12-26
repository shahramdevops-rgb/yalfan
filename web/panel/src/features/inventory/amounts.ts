// How much there is of a material, as the panel types and shows it (tasks 6.1 and 6.2b, ADR 0004), kept apart from the
// components so it is tested without a browser: a number in the material's unit, no finer than the unit is divided.
import { toLatinDigits, toPersianDigits } from '@yalfan/shared/format/digits';
import { errorMessage, t, type MessageKey } from '../../shared/i18n/fa';

/** The units in the order they are offered, and how finely each is divided: the API's own list (`MaterialUnits`). */
export const materialUnits = ['piece', 'metre', 'roll', 'kilogram', 'pack', 'spool'] as const;
export type MaterialUnit = (typeof materialUnits)[number];

const decimalPlaces: Record<MaterialUnit, number> = { piece: 0, metre: 2, roll: 1, kilogram: 3, pack: 0, spool: 0 };

const unitWords: Record<MaterialUnit, MessageKey> = {
  piece: 'unit.piece',
  metre: 'unit.metre',
  roll: 'unit.roll',
  kilogram: 'unit.kilogram',
  pack: 'unit.pack',
  spool: 'unit.spool',
};

const isUnit = (code: string): code is MaterialUnit => materialUnits.includes(code as MaterialUnit);

/** The unit's word; a code this page does not know yet (an API newer than it) is shown as it came. */
export const unitWord = (code: string) => (isUnit(code) ? t(unitWords[code]) : code);

/** The most an amount may be: the API's own limit (`Material.MaxLowLevel`). */
const most = 1_000_000;

const shown = new Intl.NumberFormat('fa-IR', { maximumFractionDigits: 3 });

/** «۱٬۲۰۰٫۵ متر». */
export const amountText = (amount: number, unit: string) =>
  t('materials.amount', { amount: shown.format(amount), unit: unitWord(unit) });

/** The amount as its box shows it, to be typed over: «۱۲٫۵», and nothing for none. */
export const typedFrom = (amount: number | null) =>
  amount === null ? '' : toPersianDigits(String(amount)).replace('.', '٫');

/** The longest text of an amount: the most there may be, grouped and with its decimals, and some room. */
export const amountMaxLength = 20;

/**
 * What is typed, as its box shows it: Persian digits, and the decimal's mark on whichever key it was typed («.»,
 * «/», «٫»). Nothing is dropped: what is no number is left for `readAmount` to refuse with a sentence, or «۵۰ تا ۶۰»
 * would quietly become ۵۰۶۰ and «بیست» an empty box, which takes the warning off.
 */
export const typedAmount = (text: string) => toPersianDigits(toLatinDigits(text).replace(/[./]/g, '٫'));

/** Thousands apart by a comma, as the panel shows them: «۱٬۵۰۰» is fifteen hundred, and «۱۲,۵» is not a number. */
const grouped = /^\d{1,3}([,،٬]\d{3})+(\.\d+)?$/;

export type ReadAmount = { amount: number | null; error?: never } | { amount?: never; error: string };

/** What the amount is of, which says what is out of its range: only a count may be zero, an empty shelf. */
export type AmountOf = 'lowLevel' | 'purchase' | 'count';

const outOfRange: Record<AmountOf, string> = {
  lowLevel: 'inventory.low_level_out_of_range',
  purchase: 'inventory.amount_out_of_range',
  count: 'inventory.count_out_of_range',
};

/** What is typed, read in the unit: the amount to send, none for an empty box, or what is wrong with it. */
export function readAmount(typed: string, unit: string, of: AmountOf = 'lowLevel'): ReadAmount {
  const marked = toLatinDigits(typed).trim().replace(/٫/g, '.');
  if (marked === '') {
    return { amount: null };
  }

  const text = grouped.test(marked) ? marked.replace(/[,،٬]/g, '') : marked;

  if (!/^\d+(\.\d+)?$/.test(text)) {
    return { error: t('materials.amountUnread') };
  }

  const amount = Number(text);
  if ((amount === 0 && of !== 'count') || amount > most) {
    return { error: errorMessage(outOfRange[of]) };
  }

  const places = isUnit(unit) ? decimalPlaces[unit] : 0;
  // Zeros at the end say nothing more: «۲٫۰» دانه is two.
  if ((String(amount).split('.')[1] ?? '').length > places) {
    return {
      error:
        places === 0
          ? t('materials.amountWhole', { unit: unitWord(unit) })
          : t('materials.amountPlaces', { unit: unitWord(unit), places: toPersianDigits(String(places)) }),
    };
  }

  return { amount };
}
