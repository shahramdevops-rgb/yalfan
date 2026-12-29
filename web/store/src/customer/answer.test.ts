import { describe, expect, test } from 'vitest';
import { clockOf, mobileShown } from './answer';
import { refusalIn } from './api';

describe('the time left until another code', () => {
  test.each([
    [120, '2:00'],
    [105, '1:45'],
    [60, '1:00'],
    [9, '0:09'],
  ])('%i seconds are %s', (seconds, shown) => {
    expect(clockOf(seconds)).toBe(shown);
  });
});

describe('his number, to be looked over', () => {
  test.each([
    ['09121234567', '0912 123 4567'],
    ['۰۹۱۲۱۲۳۴۵۶۷', '۰۹۱۲ ۱۲۳ ۴۵۶۷'],
    ['+989121234567', '+989121234567'],
    ['0912 1234567', '0912 1234567'],
  ])('%s is shown %s', (typed, shown) => {
    expect(mobileShown(typed)).toBe(shown);
  });
});

describe('why the API refused', () => {
  test.each([
    [401, { code: 'identity.otp_invalid' }, 'wrong'],
    [401, { code: 'identity.otp_expired' }, 'expired'],
    [422, { code: 'identity.codes_exhausted' }, 'noMore'],
    [400, { code: 'validation.failed', errors: [{ field: 'mobileNumber' }] }, 'mobile'],
    [400, { code: 'validation.failed', errors: [{ field: 'code' }] }, 'code'],
  ])('%i %o is %s', (status, body, refusal) => {
    expect(refusalIn(status, body)).toBe(refusal);
  });

  test.each([
    [500, undefined],
    [429, 'too many'],
    [400, { errors: [{ field: 'else' }] }],
  ])('%i with %o is a fault, not a refusal', (status, body) => {
    expect(() => refusalIn(status, body)).toThrow(String(status));
  });
});
