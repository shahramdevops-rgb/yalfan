import { describe, expect, it } from 'vitest';
import type { HistoryChange } from './historyApi';
import { t } from '../../shared/i18n/fa';
import { describeSave, foldBagsAfter, leftToRight as ltr } from './historyLines';

const change = (
  part: HistoryChange['part'],
  action: HistoryChange['action'],
  label: string | null,
  fields: HistoryChange['fields'] = [],
): HistoryChange => ({ part, action, label, fields });

const texts = (changes: HistoryChange[]) => describeSave(changes).map((line) => line.text);

const bag = (number: number, action: HistoryChange['action'], fields: HistoryChange['fields']) =>
  change('bag', action, `101-${String(number)}`, fields);

describe('describeSave', () => {
  it('lists what a new model was made with under one line, then its sizes and bags', () => {
    const lines = describeSave([
      change('model', 'created', null, [
        { name: 'name', old: null, new: 'کیف دستی' },
        { name: 'category', old: null, new: 'کوله' },
      ]),
      change('size', 'created', 'کوچک', [{ name: 'name', old: null, new: 'کوچک' }]),
      bag(1, 'created', [
        { name: 'size', old: null, new: 'کوچک' },
        { name: 'fabric', old: null, new: 'برزنت' },
        { name: 'colour', old: null, new: 'مشکی' },
      ]),
    ]);

    expect(lines).toEqual([
      { text: 'مدل ساخته شد', details: ['نام: کیف دستی', 'دسته‌بندی: کوله'] },
      { text: 'سایز «کوچک» اضافه شد' },
      { text: `کیف ${ltr('۱۰۱-۱')} اضافه شد: برزنت، مشکی، کوچک` },
    ]);
  });

  it('shows a changed field from old to new, and nothing as a dash', () => {
    expect(
      texts([
        change('model', 'updated', null, [
          { name: 'name', old: 'کیف دستی', new: 'کیف دستی چرمی' },
          { name: 'category', old: null, new: 'کوله' },
        ]),
      ]),
    ).toEqual(['نام: کیف دستی ← کیف دستی چرمی', 'دسته‌بندی: — ← کوله']);
  });

  it('says a record or a bag was turned off or on', () => {
    expect(
      texts([
        change('contractor', 'updated', null, [{ name: 'active', old: 'true', new: 'false' }]),
        bag(3, 'updated', [{ name: 'active', old: 'false', new: 'true' }]),
      ]),
    ).toEqual(['کنتراتی غیرفعال شد', `کیف ${ltr('۱۰۱-۳')} فعال شد`]);
  });

  it('says a model was put in the store or taken out of it (ADR 0060)', () => {
    expect(
      texts([
        change('model', 'updated', null, [{ name: 'inStore', old: 'false', new: 'true' }]),
        change('model', 'updated', null, [{ name: 'inStore', old: 'true', new: 'false' }]),
      ]),
    ).toEqual(['مدل در فروشگاه گذاشته شد', 'مدل از فروشگاه برداشته شد']);
  });

  it("tells a model's price typed, changed and taken off, with the amounts to be shown in words (ADR 0079)", () => {
    const price = (old: string | null, now: string | null) =>
      describeSave([change('model', 'updated', null, [{ name: 'price', old, new: now }])]);

    expect(price(null, '38000000')).toEqual([{ text: 'قیمت فروش گذاشته شد', amount: '38000000' }]);
    expect(price('38000000', '41500000')).toEqual([
      { text: 'قیمت فروش عوض شد', amount: '41500000', oldAmount: '38000000' },
    ]);
    expect(price('41500000', null)).toEqual([{ text: 'قیمت فروش برداشته شد', oldAmount: '41500000' }]);
  });

  it("tells a bag's measures typed for the model, and where they went with its first size (ADR 0081)", () => {
    expect(
      describeSave([
        change('model', 'updated', null, [{ name: 'width', old: null, new: '40' }]),
        change('size', 'updated', 'کوچک', [{ name: 'strap', old: '110', new: null }]),
      ]),
    ).toEqual([{ text: 'پهنا: — ← ۴۰ سانتی‌متر' }, { text: 'سایز «کوچک»، بند: ۱۱۰ سانتی‌متر ← —' }]);

    expect(
      describeSave([
        change('model', 'updated', null, [{ name: 'width', old: '40', new: null }]),
        change('size', 'created', 'کوچک', [
          { name: 'width', old: null, new: '40' },
          { name: 'position', old: null, new: '1' },
        ]),
      ]),
    ).toEqual([{ text: 'پهنا: ۴۰ سانتی‌متر ← —' }, { text: 'سایز «کوچک» اضافه شد', details: ['پهنا: ۴۰ سانتی‌متر'] }]);
  });

  it('says a bag of the store was made and its fabric said, by its number (11.4i)', () => {
    expect(
      texts([
        change('pattern', 'created', '2', []),
        change('pattern', 'updated', '2', [{ name: 'fabric', old: null, new: 'جیر' }]),
      ]),
    ).toEqual([
      'کیف ۲ فروشگاه ساخته شد',
      `کیف ۲ فروشگاه، ${t('history.changed', { field: 'پارچه', old: t('history.none'), new: 'جیر' })}`,
    ]);
  });

  it("says a bag's colours put right by their words, none of them, and the guess again (11.4j)", () => {
    const coloursChanged = (old: string, now: string) =>
      `کیف ۲ فروشگاه، ${t('history.changed', { field: 'رنگ‌ها', old, new: now })}`;

    expect(
      texts([
        change('pattern', 'updated', '2', [{ name: 'colours', old: null, new: 'Navy,Pink' }]),
        change('pattern', 'updated', '2', [{ name: 'colours', old: 'Navy,Pink', new: '' }]),
        change('pattern', 'updated', '2', [{ name: 'colours', old: '', new: null }]),
      ]),
    ).toEqual([
      coloursChanged('حدس از عکس', 'سرمه‌ای، صورتی'),
      coloursChanged('سرمه‌ای، صورتی', t('history.none')),
      coloursChanged(t('history.none'), 'حدس از عکس'),
    ]);
  });

  it('says a photo was put in or taken off, and makes one line of photos dragged into order (ADR 0067)', () => {
    const moved = (old: string, now: string) => change('photo', 'updated', '2', [{ name: 'position', old, new: now }]);

    expect(
      texts([
        change('photo', 'created', '2', [{ name: 'position', old: null, new: '3' }]),
        change('photo', 'updated', '2', [{ name: 'removed', old: 'false', new: 'true' }]),
        moved('1', '2'),
        moved('2', '1'),
      ]),
    ).toEqual([
      'عکسی برای کیف ۲ فروشگاه گذاشته شد',
      'عکسی از کیف ۲ فروشگاه حذف شد',
      'ترتیب عکس‌های کیف ۲ فروشگاه عوض شد',
    ]);
  });

  it('tells an IBAN set, replaced and removed apart, and never shows a number', () => {
    const iban = (old: string | null, now: string | null) =>
      texts([change('worker', 'updated', null, [{ name: 'iban', old, new: now }])]);

    expect(iban('false', 'true')).toEqual(['شبا ثبت شد']);
    expect(iban('true', 'true')).toEqual(['شبا عوض شد']);
    expect(iban('true', 'false')).toEqual(['شبا پاک شد']);
    // Written before ADR 0027: only that it changed is known.
    expect(iban(null, null)).toEqual(['شبا عوض شد']);

    const created = describeSave([change('contractor', 'created', null, [{ name: 'iban', old: null, new: 'true' }])]);
    expect(created[0]?.details).toEqual(['شبا ثبت شد']);
  });

  it('makes one line of sizes dragged into a new order, and names a renamed size by both names', () => {
    expect(
      texts([
        change('size', 'updated', 'کوچک', [{ name: 'position', old: '1', new: '2' }]),
        change('size', 'updated', 'بزرگ', [{ name: 'position', old: '2', new: '1' }]),
        change('size', 'updated', 'خیلی بزرگ', [{ name: 'name', old: 'بزرگ‌تر', new: 'خیلی بزرگ' }]),
      ]),
    ).toEqual(['ترتیب سایزها عوض شد', 'نام سایز «بزرگ‌تر» شد «خیلی بزرگ»']);
  });

  it('says a bag got the first size of its model', () => {
    expect(texts([bag(1, 'updated', [{ name: 'size', old: null, new: 'بزرگ' }])])).toEqual([
      `کیف ${ltr('۱۰۱-۱')} سایز «بزرگ» گرفت`,
    ]);
  });

  it('folds many bags of one save under one line, in their place', () => {
    const bags = Array.from({ length: foldBagsAfter + 1 }, (_, index) =>
      bag(index + 1, 'created', [
        { name: 'fabric', old: null, new: 'برزنت' },
        { name: 'colour', old: null, new: 'مشکی' },
      ]),
    );

    const lines = describeSave([
      change('model', 'created', null, [{ name: 'name', old: null, new: 'کوله' }]),
      ...bags,
      change('rate', 'created', 'تنه', [{ name: 'amount', old: null, new: '10000' }]),
    ]);

    expect(lines.map((line) => line.text)).toEqual(['مدل ساخته شد', '۷ کیف اضافه شد', 'نرخ تنه از ']);
    expect(lines[1]?.folded).toBe(true);
    expect(lines[1]?.details).toHaveLength(foldBagsAfter + 1);
    expect(lines[1]?.details?.[0]).toBe(`کیف ${ltr('۱۰۱-۱')} اضافه شد: برزنت، مشکی`);
  });

  it('keeps a few bags as lines of their own', () => {
    const bags = Array.from({ length: foldBagsAfter }, (_, index) =>
      bag(index + 1, 'updated', [{ name: 'active', old: 'true', new: 'false' }]),
    );

    const lines = describeSave(bags);

    expect(lines).toHaveLength(foldBagsAfter);
    expect(lines.some((line) => line.folded)).toBe(false);
  });

  it('shows a new rate with its part, its first day and its amount', () => {
    expect(
      describeSave([
        change('rate', 'created', 'تنه', [
          { name: 'amount', old: null, new: '1200000' },
          { name: 'startsOn', old: null, new: '2026-12-22' },
        ]),
      ]),
    ).toEqual([{ text: 'نرخ تنه از ۱ دی ۱۴۰۵', amount: '1200000' }]);
  });

  it('says on which side a part was added, and for an outside part its kind of work', () => {
    expect(
      texts([
        change('part', 'created', 'تنه', [
          { name: 'name', old: null, new: 'تنه' },
          { name: 'place', old: null, new: 'Outside' },
          { name: 'stage', old: null, new: 'دوخت' },
        ]),
        change('part', 'created', 'اتوکاری', [
          { name: 'name', old: null, new: 'اتوکاری' },
          { name: 'place', old: null, new: 'Inside' },
        ]),
      ]),
    ).toEqual(['قسمت «تنه» اضافه شد: بیرون کارگاه، دوخت', 'قسمت «اتوکاری» اضافه شد: داخل کارگاه']);
  });

  it('makes one line of parts dragged into a new order, and tells a renamed, switched or re-kinded part', () => {
    expect(
      texts([
        change('part', 'updated', 'تنه', [{ name: 'position', old: '1', new: '2' }]),
        change('part', 'updated', 'دسته', [{ name: 'position', old: '2', new: '1' }]),
        change('part', 'updated', 'دسته دوشی', [{ name: 'name', old: 'دسته', new: 'دسته دوشی' }]),
        change('part', 'updated', 'جیب عقب', [{ name: 'active', old: 'true', new: 'false' }]),
        change('part', 'updated', 'تنه', [{ name: 'stage', old: 'دوخت', new: 'دوخت دسته' }]),
      ]),
    ).toEqual([
      'ترتیب قسمت‌ها عوض شد',
      'نام قسمت «دسته» شد «دسته دوشی»',
      'قسمت «جیب عقب» غیرفعال شد',
      'قسمت «تنه»، نوع کار: دوخت ← دوخت دسته',
    ]);
  });

  it('says a stage was ticked or unticked, and shows a start date and a mobile as the panel does', () => {
    expect(
      texts([
        change('worker', 'updated', null, [
          { name: 'startDate', old: '2021-03-21', new: '2019-09-23' },
          { name: 'mobileNumber', old: '09121234567', new: '09351234567' },
        ]),
        change('stage', 'deleted', 'دوخت'),
        change('stage', 'created', 'بسته‌بندی'),
      ]),
    ).toEqual([
      'شروع کار: ۱ فروردین ۱۴۰۰ ← ۱ مهر ۱۳۹۸',
      `شمارهٔ موبایل: ${ltr('۰۹۱۲ ۱۲۳ ۴۵۶۷')} ← ${ltr('۰۹۳۵ ۱۲۳ ۴۵۶۷')}`,
      'مرحلهٔ «دوخت» برداشته شد',
      'مرحلهٔ «بسته‌بندی» اضافه شد',
    ]);
  });
});
