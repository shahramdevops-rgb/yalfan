import { describe, expect, it } from 'vitest';
import { errorMessage, t } from '../../shared/i18n/fa';
import { amountText, materialUnits, readAmount, typedAmount, typedFrom, unitWord } from './amounts';

describe('amountText', () => {
  it('says the amount in Persian digits with its unit', () => {
    expect(amountText(1200.5, 'metre')).toBe('۱٬۲۰۰٫۵ متر');
    expect(amountText(20, 'piece')).toBe('۲۰ دانه');
  });

  it('has a word for each unit, and shows one it does not know as it came', () => {
    expect(materialUnits.map(unitWord)).toEqual(['دانه', 'متر', 'طاقه', 'کیلو', 'بسته', 'دوک']);
    expect(unitWord('gallon')).toBe('gallon');
  });
});

describe('typedAmount', () => {
  it('shows digits of any keyboard and one mark for the decimal, whichever key it came from', () => {
    expect(typedAmount('12.5')).toBe('۱۲٫۵');
    expect(typedAmount('۱۲/۵')).toBe('۱۲٫۵');
    expect(typedAmount('٣٢')).toBe('۳۲');
  });

  it('drops nothing, so what is no number is refused and never becomes another one', () => {
    for (const text of ['بیست', '۲ و نیم', '۵۰ تا ۶۰', '-5', '12,5', '1,00', '۱۲٫۵ متر']) {
      expect(readAmount(typedAmount(text), 'metre'), text).toEqual({ error: t('materials.amountUnread') });
    }
  });

  it('reads back what it shows', () => {
    expect(typedFrom(12.5)).toBe('۱۲٫۵');
    expect(typedFrom(null)).toBe('');
    expect(typedAmount(typedFrom(12.5))).toBe('۱۲٫۵');
  });
});

describe('readAmount', () => {
  it('reads an amount in its unit, and an empty box as none', () => {
    expect(readAmount('۱۲٫۵', 'metre')).toEqual({ amount: 12.5 });
    expect(readAmount('۰٫۵', 'roll')).toEqual({ amount: 0.5 });
    expect(readAmount('۰٫۱۲۵', 'kilogram')).toEqual({ amount: 0.125 });
    expect(readAmount('۲٫۰', 'piece')).toEqual({ amount: 2 });
    expect(readAmount('', 'piece')).toEqual({ amount: null });
    expect(readAmount('  ', 'piece')).toEqual({ amount: null });
  });

  it('reads thousands apart by a comma as thousands, never as a decimal', () => {
    expect(readAmount(typedAmount('1,000'), 'piece')).toEqual({ amount: 1000 });
    expect(readAmount(typedAmount('۱،۵۰۰'), 'metre')).toEqual({ amount: 1500 });
    expect(readAmount(typedAmount('۱٬۲۰۰٫۵'), 'metre')).toEqual({ amount: 1200.5 });
    expect(readAmount(typedAmount('1,000,000'), 'piece')).toEqual({ amount: 1_000_000 });
  });

  it('refuses what is finer than the unit is divided, naming the unit', () => {
    expect(readAmount('۲٫۵', 'piece')).toEqual({ error: t('materials.amountWhole', { unit: 'دانه' }) });
    expect(readAmount('۲٫۲۵۵', 'metre')).toEqual({ error: t('materials.amountPlaces', { unit: 'متر', places: '۲' }) });
  });

  it('refuses nothing, too much, and what is no number', () => {
    const outOfRange = { error: errorMessage('inventory.low_level_out_of_range') };
    expect(readAmount('۰', 'piece')).toEqual(outOfRange);
    expect(readAmount('۱۰۰۰۰۰۱', 'piece')).toEqual(outOfRange);
    expect(readAmount('۱۰۰۰۰۰۰', 'piece')).toEqual({ amount: 1_000_000 });
    expect(readAmount('۰', 'piece', 'count')).toEqual({ amount: 0 });
    expect(readAmount('۰', 'piece', 'purchase')).toEqual({ error: errorMessage('inventory.amount_out_of_range') });
    expect(readAmount('۱۰۰۰۰۰۱', 'piece', 'count')).toEqual({ error: errorMessage('inventory.count_out_of_range') });
    expect(readAmount('۱٫۲٫۳', 'metre')).toEqual({ error: t('materials.amountUnread') });
    expect(readAmount('٫۵', 'metre')).toEqual({ error: t('materials.amountUnread') });
  });
});
