import type { components } from '../shared/api/schema';

// The bags' photos as the store shows them (ADR 0068): files the API made in every size when the
// workshop put them in (ADR 0067), at the store's own address, `/photos/{id}/{width}.avif` and `.jpg`.
// Each page tells the browser how wide it shows a photo, and the browser asks for the smallest file
// that fills it on that screen, so a phone downloads a phone's photo.

export type StorePhoto = components['schemas']['StorePhoto'];

/** AVIF, half a JPEG's weight (ADR 0067 point 13), and JPEG for a browser that cannot read it. */
export type PhotoFormat = 'avif' | 'jpg';

/** A photo's address in one width and format. Never changes: another photo is another address. */
export function photoUrl(photo: StorePhoto, width: number, format: PhotoFormat): string {
  return `/photos/${photo.id}/${width}.${format}`;
}

/** Every width the photo is made in, for `srcset`, so the browser picks one for its screen. */
export function srcSetOf(photo: StorePhoto, format: PhotoFormat): string {
  return photo.widths.map((width) => `${photoUrl(photo, width, format)} ${width}w`).join(', ');
}

/**
 * The one a browser that reads no `srcset` gets: the widest up to a card's on a large screen, since
 * such a browser is old and most likely slow.
 */
export function fallbackOf(photo: StorePhoto): string {
  const fitting = photo.widths.filter((width) => width <= fallbackWidth);
  return photoUrl(photo, fitting.at(-1) ?? Math.min(...photo.widths), 'jpg');
}

const fallbackWidth = 720;

/**
 * How wide a card's photo is shown, for `sizes`, by the grid's steps (globals.css, `bag-grid`): four
 * across from 64rem, in the column of at most 82.5rem, so never wider than 280 px; two across below.
 * Close enough that the browser never picks a file too small for the frame, and never one twice too
 * large. `sizes` cannot read CSS variables, so the margins are the room they take at those widths.
 */
export const cardSizes = '(min-width: 82.5rem) 280px, (min-width: 64rem) 21vw, 45vw';

/** The four cards beside a bag (globals.css, `bag-row`): four across from 43.75rem. */
export const rowSizes = '(min-width: 82.5rem) 280px, (min-width: 43.75rem) 21vw, 45vw';

/**
 * A bag's own photo on its page: the larger of its two columns from the store's `wide` step, at most
 * 650 px in the widest column; the whole screen's width on a phone, where it reaches its edges.
 */
export const pageSizes = '(min-width: 82.5rem) 650px, (min-width: 56.25rem) 49vw, 100vw';

/** A frame a photo fills whole, cut by it: its width to its height, and how wide it is by the store's steps. */
interface Frame {
  ratio: number;
  /** In the widest column, 82.5rem and over. */
  px: number;
  /** From the store's `wide` step, and below it, each in hundredths of the screen's width. */
  wide: number;
  phone: number;
}

/**
 * `sizes` for a photo that fills a frame of another shape (the first page's, task 11.4h): one wider than its
 * frame is drawn as high as the frame and wider than it, the ends cut off, so it is asked for that much larger.
 * Else a photo taken on its side would be blurred in a tall frame.
 */
export function sizesIn({ ratio, px, wide, phone }: Frame, photo: StorePhoto): string {
  const over = Math.max(1, photo.width / photo.height / ratio);
  const drawn = (width: number) => Math.round(width * over);
  return `(min-width: 82.5rem) ${drawn(px)}px, (min-width: 56.25rem) ${drawn(wide)}vw, ${drawn(phone)}vw`;
}

/** The first page's photo at its top, 4:5, beside the headline. */
export const topFrame: Frame = { ratio: 4 / 5, px: 540, wide: 43, phone: 92 };

/** One of the workshop's steps, 16:10, three across in the tint box. */
export const stepFrame: Frame = { ratio: 16 / 10, px: 340, wide: 27, phone: 80 };

/**
 * A group's wide frame on the first page, 4:3, by how many stand across, whole or its half with one bag of
 * the pair.
 */
export function groupFrame(across: number, half: boolean): Frame {
  const whole = { ratio: 4 / 3, px: 1210 / across, wide: 91 / across, phone: across > 3 ? 45 : 92 };
  return half ? { ratio: 2 / 3, px: whole.px / 2, wide: whole.wide / 2, phone: whole.phone / 2 } : whole;
}

/** How much closer than its frame a print's square shows the bag, so its cloth fills it (globals.css, `cloth`). */
const clothZoom = 2.6;
/** A print's square on the first page, six across, three on a phone, on the cloth of a bag's own photo. */
export const clothFrame: Frame = { ratio: 1, px: 190 * clothZoom, wide: 15 * clothZoom, phone: 30 * clothZoom };
