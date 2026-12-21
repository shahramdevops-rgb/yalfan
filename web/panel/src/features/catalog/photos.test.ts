import { describe, expect, it } from 'vitest';
import { patternsOf, photoAddress, photosOf } from './photos';

const option = (id: string, name: string, isActive = true) => ({ id, name, isActive });
const canvas = option('canvas', 'برزنت');
const oldFabric = option('old', 'مخمل', false);
const black = option('black', 'مشکی');
const navy = option('navy', 'سرمه‌ای');
const bag = (fabric = canvas, colour = black, isActive = true) => ({ fabric, colour, isActive });
const photo = (id: string, fabricId: string, colourId: string) => ({ id, fabricId, colourId });

describe('patternsOf', () => {
  it('names each fabric and colour once, whatever its sizes, in the order the bags were added', () => {
    const patterns = patternsOf([bag(canvas, navy), bag(canvas, navy), bag(), bag()], []);

    expect(patterns.map((pattern) => pattern.name)).toEqual(['برزنت سرمه‌ای', 'برزنت مشکی']);
  });

  it('counts one as made while any size of it is', () => {
    expect(patternsOf([bag(canvas, black, false), bag()], [])[0]?.isActive).toBe(true);
    expect(patternsOf([bag(), bag(canvas, black, false)], [])[0]?.isActive).toBe(true);
  });

  it('leaves out one no longer made, unless photos from before are on it', () => {
    const bags = [bag(), bag(canvas, navy, false), bag(oldFabric, black)];

    expect(patternsOf(bags, []).map((pattern) => pattern.name)).toEqual(['برزنت مشکی']);
    expect(patternsOf(bags, [photo('1', 'old', 'black')])).toEqual([
      { fabricId: 'canvas', colourId: 'black', name: 'برزنت مشکی', isActive: true },
      { fabricId: 'old', colourId: 'black', name: 'مخمل مشکی', isActive: false },
    ]);
  });
});

describe('photosOf', () => {
  it('keeps the order of the photos of one fabric and colour', () => {
    const photos = [photo('2', 'canvas', 'black'), photo('3', 'canvas', 'navy'), photo('1', 'canvas', 'black')];

    expect(photosOf(photos, { fabricId: 'canvas', colourId: 'black' }).map((each) => each.id)).toEqual(['2', '1']);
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
