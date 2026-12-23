// The geometry of a bag's zoom (task 11.4c, src/catalog/Zoom.tsx), apart from the component so each rule
// is tested on its own. A photo on the zoom's screen is its fitted size times `scale`, its centre moved
// `x` and `y` pixels from the screen's centre: right and down are positive in every language, since a
// photo has no reading direction.

export interface Size {
  width: number;
  height: number;
}

export interface Point {
  x: number;
  y: number;
}

/** Where a photo stands on the zoom's screen. */
export interface View extends Point {
  /** Its size over its size when fitted, from 1 (whole) to `closest`. */
  scale: number;
}

/** The photo whole, in the middle of the screen. */
export const fitted: View = { scale: 1, x: 0, y: 0 };

/** How much closer a click, a tap or the button takes it: the drawing's (docs/design/store.md). */
export const closer = 2.5;

/** As close as two fingers or a trackpad take it. */
export const closest = 4;

const within = (value: number, least: number, most: number) => Math.min(Math.max(value, least), most);

/**
 * The photo's size when it is whole on the screen. Room is kept above and below it for the close button
 * and the bar, as much as `margin` and never more than a tenth of a short screen's height each, so a
 * landscape phone still shows the photo large.
 */
export function fitIn(screen: Size, photo: Size, margin: number): Size {
  const room = Math.min(margin, screen.height * 0.1);
  const factor = Math.min(screen.width / photo.width, (screen.height - 2 * room) / photo.height);
  return { width: photo.width * factor, height: photo.height * factor };
}

/** How far the photo moves each way at `scale` before one of its edges comes inside the screen. */
export function reach(scale: number, fit: Size, screen: Size): Point {
  return {
    x: Math.max(0, (fit.width * scale - screen.width) / 2),
    y: Math.max(0, (fit.height * scale - screen.height) / 2),
  };
}

/** The view kept on the photo: never closer than `closest` or farther than whole, never past an edge. */
export function held(view: View, fit: Size, screen: Size): View {
  const scale = within(view.scale, 1, closest);
  const { x, y } = reach(scale, fit, screen);
  // `+ 0` turns -0 into 0, which reads the same and compares equal in a test.
  return { scale, x: within(view.x, -x, x) + 0, y: within(view.y, -y, y) + 0 };
}

/**
 * Two fingers moved from `from` to `to`, each their distance apart and the point between them (from the
 * screen's centre): the photo grows by how far they spread, and the point of it that was under them stays
 * under them. A click, a tap and a trackpad's pinch are the same with a point that does not move.
 */
export function pinched(
  start: View,
  from: { distance: number; middle: Point },
  to: { distance: number; middle: Point },
  fit: Size,
  screen: Size,
): View {
  const scale = within((start.scale * to.distance) / from.distance, 1, closest);
  const grown = scale / start.scale;
  return held(
    {
      scale,
      x: to.middle.x - grown * (from.middle.x - start.x),
      y: to.middle.y - grown * (from.middle.y - start.y),
    },
    fit,
    screen,
  );
}

/** Taken to `scale` with the point at `point` (from the screen's centre) staying where it is. */
export function scaledAt(view: View, scale: number, point: Point, fit: Size, screen: Size): View {
  return pinched(view, { distance: 1, middle: point }, { distance: scale / view.scale, middle: point }, fit, screen);
}

/**
 * Under a mouse the photo follows it, as drawn: the pointer at an edge of the screen shows that edge of
 * the photo, at its middle the photo's middle. `pointer` is where it is, from 0 to 1 across and down.
 */
export function underPointer(scale: number, pointer: Point, fit: Size, screen: Size): View {
  const most = reach(scale, fit, screen);
  return held({ scale, x: most.x * (1 - 2 * pointer.x), y: most.y * (1 - 2 * pointer.y) }, fit, screen);
}

/** How far a swipe must go, of the screen's width, or how fast, in pixels a millisecond, to turn the photo. */
const farEnough = 0.18;
const fastEnough = 0.4;

/**
 * Where a swipe lands: on the next photo or the one before when the finger went far or fast enough toward
 * it, else back on the same. `toward` is how far it went toward the next photo, `speed` how fast; the
 * first and the last photos go no further.
 */
export function landing(place: number, count: number, toward: number, speed: number, width: number): number {
  const step =
    toward > width * farEnough || (toward > 0 && speed > fastEnough)
      ? 1
      : toward < -width * farEnough || (toward < 0 && speed < -fastEnough)
        ? -1
        : 0;
  return within(place + step, 0, count - 1);
}
