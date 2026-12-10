import { describe, expect, it } from 'vitest';
import { ibanLastFour } from './iban';

describe('ibanLastFour', () => {
  it('reads the last four digits of the masked form the API sends', () => {
    expect(ibanLastFour('IR** **** **** **** **** **10 01')).toBe('۱۰۰۱');
  });
});
