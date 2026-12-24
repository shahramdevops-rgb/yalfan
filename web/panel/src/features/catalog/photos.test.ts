import { describe, expect, it } from 'vitest';
import type { components } from '../../shared/api/schema';
import { colourFamilies, newestPattern, patternCode, photoAddress, withOne, type ColourFamily } from './photos';

describe('newestPattern', () => {
  it('finds the bag a new photo has just made, the one with the highest number', () => {
    expect(newestPattern([{ number: 1 }, { number: 4 }, { number: 3 }])).toEqual({ number: 4 });
    expect(newestPattern([])).toBeUndefined();
  });
});

describe('patternCode', () => {
  it('is the model and the bag, as the buyer says it on the telephone', () => {
    expect(patternCode(101, 2)).toBe('101-2');
  });
});

describe('photoAddress', () => {
  it('asks for the smallest copy that is wide enough, or the largest there is', () => {
    const made = { id: 'p', widths: [360, 540, 720] };

    expect(photoAddress(made, 300, 'avif')).toBe('/photos/p/360.avif');
    expect(photoAddress(made, 361, 'jpg')).toBe('/photos/p/540.jpg');
    expect(photoAddress(made, 2000, 'jpg')).toBe('/photos/p/720.jpg');
  });
});

describe('colourFamilies', () => {
  it("are the thirteen the API sends, in the store filter's order", () => {
    const sent: readonly components['schemas']['ColourFamily'][] = colourFamilies;
    const named: readonly ColourFamily[] = sent;

    expect(named).toHaveLength(13);
    expect(new Set(named).size).toBe(13);
  });
});

describe('withOne', () => {
  it('takes off a colour the bag has and keeps the others in their order', () => {
    expect(withOne(['navy', 'pink', 'cream'], 'pink', false)).toEqual(['navy', 'cream']);
  });

  it('adds a colour it has not after the others', () => {
    expect(withOne(['navy'], 'yellow', true)).toEqual(['navy', 'yellow']);
    expect(withOne([], 'red', true)).toEqual(['red']);
  });

  it('leaves one already on, or already off, as it is', () => {
    expect(withOne(['navy', 'pink'], 'navy', true)).toEqual(['navy', 'pink']);
    expect(withOne(['navy'], 'pink', false)).toEqual(['navy']);
  });
});
