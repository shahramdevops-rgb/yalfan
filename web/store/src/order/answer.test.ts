import { describe, expect, test } from 'vitest';
import { dayIn } from '../i18n/dates';
import { firstAnswer, orderOf, refusalIn, shownFields, shownIn, typedIn } from './answer';

const formOf = (fields: Record<string, string>) => {
  const form = new FormData();
  Object.entries(fields).forEach(([name, value]) => form.set(name, value));
  return form;
};

const size = '0193a9c0-0003-7000-8000-000000000001';
const key = '7d0f6c2e-1111-4222-8333-444455556666';

describe('what is typed in the form', () => {
  test('is kept as it was typed, without the space around it', () => {
    const typed = typedIn(
      formOf({ buyerName: ' سارا ', city: 'همدان', isGift: 'on', giftMessage: 'تولدت\nمبارک', method: 'vatan' }),
    );
    expect(typed).toEqual({
      ...firstAnswer.typed,
      buyerName: 'سارا',
      city: 'همدان',
      isGift: true,
      giftMessage: 'تولدت\nمبارک',
      method: 'vatan',
    });
  });

  test('has a line’s end as one character, as its field counts it, where a browser sends two', () => {
    expect(typedIn(formOf({ giftMessage: 'تولدت\r\nمبارک\rسارا\r\n' })).giftMessage).toBe('تولدت\nمبارک\nسارا');
  });

  test.each([undefined, null, 'x', 7, { get: 1 }, new FormData()])('of %o is an empty form', (form) => {
    expect(typedIn(form)).toEqual(firstAnswer.typed);
    expect(shownIn(form)).toEqual({ bags: [], bagsTotal: -1, postCost: -1 });
  });

  test('is cut short where nobody types so much, and a way of sending there is not is the post', () => {
    const typed = typedIn(formOf({ address: 'ا'.repeat(5000), method: 'drone' }));
    expect(typed.address).toHaveLength(1000);
    expect(typed.method).toBe('post');
  });
});

describe('what the page said it sells', () => {
  const shown = {
    bags: [
      { number: 109, key: 2, size, count: 3 },
      { number: 108, key: 1, size: null, count: 1 },
    ],
    bagsTotal: 143_000_000,
    postCost: 0,
  };

  test('goes with the form and comes back the same', () => {
    expect(shownIn(formOf(shownFields(shown)))).toEqual(shown);
  });

  test.each(['', '-5', '1e9', '12.5', 'NaN', '9'.repeat(16)])(
    'with an amount of «%s» is no amount the API takes',
    (text) => {
      expect(shownIn(formOf({ shownBags: text })).bagsTotal).toBe(-1);
    },
  );

  test('is ordered with what was typed', () => {
    const typed = { ...firstAnswer.typed, formKey: key, buyerName: 'سارا', method: 'tipax' as const };
    expect(orderOf(typed, shown)).toMatchObject({
      formKey: key,
      buyerName: 'سارا',
      method: 'tipax',
      bags: [
        { number: 109, key: 2, sizeId: size, count: 3 },
        { number: 108, key: 1, sizeId: null, count: 1 },
      ],
      shownBags: 143_000_000,
      shownPost: 0,
    });
    // A gift by the post, though another way was ticked before it was one, and is hidden since.
    expect(orderOf({ ...typed, isGift: true }, shown).method).toBe('post');
    expect(orderOf({ ...typed, formKey: 'mine' }, shown).formKey).toBeNull();
  });
});

describe('why the API refused an order', () => {
  test.each([
    [409, 'sales.prices_changed', 'pricesChanged'],
    [409, 'sales.bag_not_sold', 'bagNotSold'],
    [422, 'sales.too_many_orders', 'tooMany'],
  ])('%i %s is %s', (status, code, error) => {
    expect(refusalIn(status, { code })).toEqual({ faults: {}, error });
  });

  test('names every field that is wrong, each once', () => {
    const errors = [
      { field: 'buyerName', code: 'validation.required' },
      { field: 'address', code: 'validation.too_long' },
      { field: 'postalCode', code: 'sales.postal_code_invalid' },
      { field: 'receiverMobile', code: 'validation.required' },
      { field: 'receiverMobile', code: 'mobile.invalid' },
    ];
    expect(refusalIn(400, { code: 'validation.failed', errors })).toEqual({
      faults: { buyerName: 'missing', address: 'tooLong', postalCode: 'wrong', receiverMobile: 'missing' },
      error: null,
    });
  });

  test.each([
    [500, undefined],
    [400, { code: 'validation.failed', errors: [] }],
    [400, { code: 'validation.failed', errors: [{ field: 'formKey', code: 'validation.required' }] }],
    [400, { code: 'validation.failed', errors: [{ field: 'bags', code: 'validation.required' }] }],
    [429, 'too many'],
  ])('%i with %o is a fault of ours', (status, body) => {
    expect(() => refusalIn(status, body)).toThrow();
  });
});

test('a day is the workshop’s own, not the server’s', () => {
  expect(dayIn('2026-12-30T08:00:00Z')).toBe('۹ دی ۱۴۰۵');
  expect(dayIn('2026-12-30T20:29:00Z')).toBe('۹ دی ۱۴۰۵');
  expect(dayIn('2026-12-30T20:31:00Z')).toBe('۱۰ دی ۱۴۰۵');
});
