import { describe, expect, it } from 'vitest';
import { closest, fitIn, fitted, held, landing, pinched, reach, scaledAt, underPointer } from './zoomView';

// A computer's screen and a phone's, and a photo of 4 to 5 fitted in each.
const computer = { width: 1280, height: 800 };
const phone = { width: 390, height: 844 };
const photo = { width: 1600, height: 2000 };

describe("a bag's photo in the zoom", () => {
  it('is whole on the screen, with room above and below for the buttons where the screen is short', () => {
    const onComputer = fitIn(computer, photo, 72);
    expect(onComputer.width).toBeCloseTo(524.8);
    expect(onComputer.height).toBeCloseTo(656);
    // A phone's screen is tall enough: the photo is as wide as it, the room not needed.
    expect(fitIn(phone, photo, 72)).toEqual({ width: 390, height: 487.5 });
    // A phone turned on its side keeps no more than a tenth of its height above and below.
    expect(fitIn({ width: 844, height: 390 }, photo, 72).height).toBeCloseTo(312);
  });

  it('moves only as far as its edges, and not at all where it is narrower than the screen', () => {
    const fit = fitIn(computer, photo, 72);
    expect(reach(1, fit, computer)).toEqual({ x: 0, y: 0 });
    const most = reach(2.5, fit, computer);
    expect(most.x).toBeCloseTo((524.8 * 2.5 - 1280) / 2);
    expect(most.y).toBeCloseTo((656 * 2.5 - 800) / 2);
    const kept = held({ scale: 2.5, x: 5000, y: -5000 }, fit, computer);
    expect(kept.x).toBeCloseTo(16);
    expect(kept.y).toBeCloseTo(-420);
  });

  it('is never closer than the closest nor farther than whole', () => {
    const fit = fitIn(phone, photo, 72);
    expect(held({ scale: 9, x: 0, y: 0 }, fit, phone).scale).toBe(closest);
    expect(held({ scale: 0.5, x: 40, y: 40 }, fit, phone)).toEqual(fitted);
  });

  it('keeps the point that was tapped under the finger as it comes closer', () => {
    const fit = fitIn(phone, photo, 72);
    // A tap 100 px to the right of the middle and 50 above it: that point of the photo stays there.
    const view = scaledAt(fitted, 2.5, { x: 100, y: -50 }, fit, phone);
    expect(view).toEqual({ scale: 2.5, x: -150, y: 75 });
    // A tap at the photo's edge: it cannot move past it.
    expect(scaledAt(fitted, 2.5, { x: 195, y: 0 }, fit, phone).x).toBe(-reach(2.5, fit, phone).x);
  });

  it('grows under two fingers by how far they spread, and moves with them', () => {
    const fit = fitIn(phone, photo, 72);
    const start = { scale: 2, x: 0, y: 0 };
    // Twice as far apart, about the middle: twice the size, the middle kept.
    expect(
      pinched(start, { distance: 100, middle: { x: 0, y: 0 } }, { distance: 200, middle: { x: 0, y: 0 } }, fit, phone),
    ).toEqual({ scale: 4, x: 0, y: 0 });
    // The same spread with both fingers moved 30 px down: the photo comes down with them.
    expect(
      pinched(start, { distance: 100, middle: { x: 0, y: 0 } }, { distance: 150, middle: { x: 0, y: 30 } }, fit, phone),
    ).toEqual({ scale: 3, x: 0, y: 30 });
    // Pinched in past whole: whole, in the middle.
    expect(
      pinched(
        start,
        { distance: 200, middle: { x: 20, y: 20 } },
        { distance: 50, middle: { x: 20, y: 20 } },
        fit,
        phone,
      ),
    ).toEqual(fitted);
  });

  it('follows a mouse: its edge at the screen’s edge, its middle at the middle', () => {
    const fit = fitIn(computer, photo, 72);
    const most = reach(2.5, fit, computer);
    expect(underPointer(2.5, { x: 0.5, y: 0.5 }, fit, computer)).toEqual({ scale: 2.5, x: 0, y: 0 });
    expect(underPointer(2.5, { x: 0, y: 1 }, fit, computer)).toEqual({ scale: 2.5, x: most.x, y: -most.y });
  });

  it('turns to the next photo on a swipe far or fast enough toward it, and not past the ends', () => {
    // A swipe of a fifth of the screen, slowly: the next one.
    expect(landing(0, 3, 80, 0.1, 390)).toBe(1);
    // Short and slow: the same one again.
    expect(landing(1, 3, 30, 0.1, 390)).toBe(1);
    // Short but fast, either way: a flick.
    expect(landing(1, 3, 30, 0.8, 390)).toBe(2);
    expect(landing(1, 3, -30, -0.8, 390)).toBe(0);
    // The first has none before it, the last none after it.
    expect(landing(0, 3, -200, -1, 390)).toBe(0);
    expect(landing(2, 3, 200, 1, 390)).toBe(2);
  });
});
