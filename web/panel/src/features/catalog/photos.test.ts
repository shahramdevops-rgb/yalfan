import { describe, expect, it } from 'vitest';
import { newestPattern, patternCode, photoAddress } from './photos';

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
