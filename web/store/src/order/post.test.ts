import { describe, expect, test } from 'vitest';
import { postCostOf, postCostShown, postSentence } from './post';

const post = { price: 2_000_000, freeFrom: 60_000_000 };

describe('what the post costs', () => {
  test.each([
    [1, 2_000_000],
    [59_999_999, 2_000_000],
    [60_000_000, 0],
    [90_000_000, 0],
  ])('for bags of %i is %i', (bags, cost) => {
    expect(postCostOf(post, bags)).toBe(cost);
  });

  test('is never nothing when no purchase makes it free', () => {
    expect(postCostOf({ ...post, freeFrom: null }, 900_000_000)).toBe(2_000_000);
  });

  test('is said in words', () => {
    expect(postCostShown(2_000_000)).toBe('۲٬۰۰۰٬۰۰۰ ریال');
    expect(postCostShown(0)).toBe('رایگان');
    // The workshop's own sentence, which stood in its text until the store began to write it (ADR 0100).
    expect(postSentence(post)).toBe(
      'هزینهٔ پست ۲٬۰۰۰٬۰۰۰ ریال است و هنگام خرید پرداخت می‌شود؛ برای خرید ۶۰٬۰۰۰٬۰۰۰ ریال و بیشتر، پست رایگان است.',
    );
    expect(postSentence({ ...post, freeFrom: null })).toBe('هزینهٔ پست ۲٬۰۰۰٬۰۰۰ ریال است و هنگام خرید پرداخت می‌شود.');
  });
});
