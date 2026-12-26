import { expect, it } from 'vitest';
import { addDays } from './days';

it('counts days on the calendar, across a month and a year, forward and back', () => {
  expect(addDays('2026-11-25', 12)).toBe('2026-12-07');
  expect(addDays('2026-12-25', 10)).toBe('2027-01-04');
  expect(addDays('2027-01-04', -10)).toBe('2026-12-25');
});
