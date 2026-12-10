import { describe, expect, it } from 'vitest';
import { balanceTitle } from './home';

describe('his balance', () => {
  it('says whose it is, to him', () => {
    expect([120000, '-50000', 0].map((balance) => balanceTitle(balance as never))).toEqual([
      'طلب شما از کارگاه',
      'بدهی شما به کارگاه',
      'حساب شما صاف است',
    ]);
  });
});
