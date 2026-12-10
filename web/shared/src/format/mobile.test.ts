import { describe, expect, it } from 'vitest';
import { formatMobile } from './mobile';

describe('formatMobile', () => {
  it('groups a stored mobile as it is read aloud, in Persian digits', () => {
    expect(formatMobile('09121234567')).toBe('۰۹۱۲ ۱۲۳ ۴۵۶۷');
  });

  it('only puts anything else in Persian digits', () => {
    expect(formatMobile('0912')).toBe('۰۹۱۲');
  });
});
