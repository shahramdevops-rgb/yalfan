import { describe, expect, it } from 'vitest';
import { fallbackOf, groupFrame, photoUrl, sizesIn, srcSetOf, topFrame, type StorePhoto } from './photos';

const id = '0193f1c2-7d3e-7a10-9b2c-4d5e6f708192';

function photo(widths: number[]): StorePhoto {
  return { id, width: widths.at(-1) ?? 360, height: 2000, widths };
}

describe('a bag photo in the store', () => {
  it('is at the store’s own address, by its id, width and format', () => {
    expect(photoUrl(photo([360, 540]), 540, 'avif')).toBe(`/photos/${id}/540.avif`);
  });

  it('offers every width it is made in, so the browser picks one for its screen', () => {
    expect(srcSetOf(photo([360, 540, 720]), 'jpg')).toBe(
      `/photos/${id}/360.jpg 360w, /photos/${id}/540.jpg 540w, /photos/${id}/720.jpg 720w`,
    );
  });

  it('gives a browser that reads no srcset a JPEG no wider than a large card needs', () => {
    expect(fallbackOf(photo([360, 540, 720, 1080, 1440, 2160]))).toBe(`/photos/${id}/720.jpg`);
    expect(fallbackOf(photo([360, 540, 640]))).toBe(`/photos/${id}/640.jpg`);
  });

  it('gives a photo made only wider than that its smallest file', () => {
    expect(fallbackOf(photo([800]))).toBe(`/photos/${id}/800.jpg`);
  });

  it('is asked for as wide as it is drawn in a frame it fills, its ends cut off', () => {
    const shaped = (width: number, height: number) => ({ ...photo([360]), width, height });
    expect(sizesIn(topFrame, shaped(1600, 2000))).toBe('(min-width: 82.5rem) 540px, (min-width: 56.25rem) 43vw, 92vw');
    // Narrower than its frame it is as wide as the frame, cut above and below.
    expect(sizesIn(topFrame, shaped(1000, 2000))).toBe(sizesIn(topFrame, shaped(1600, 2000)));
    // On its side, 3:2 in 4:5: nearly twice the frame's width.
    expect(sizesIn(topFrame, shaped(3000, 2000))).toMatch(/^\(min-width: 82\.5rem\) 101[23]px/);
    // A bag's 4:5 in half of a wide frame, 2:3.
    expect(sizesIn(groupFrame(3, true), shaped(1600, 2000))).toBe(
      '(min-width: 82.5rem) 242px, (min-width: 56.25rem) 18vw, 55vw',
    );
  });
});
