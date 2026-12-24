// What a model's bags in the store need beside the components, kept apart so it is tested without a
// browser (task 11.4i, ADR 0067).

/** The heaviest file the API takes; asked here first, so a video chosen by mistake is not sent for nothing. */
export const maxPhotoBytes = 25 * 1024 * 1024;

/** The kinds of picture the API reads. An iPhone gives a JPEG in place of its own kind when asked for these. */
export const photoTypes = 'image/jpeg,image/png,image/webp';

/**
 * The bag a new photo has just made: the one with the highest number, since a bag's number is the model's
 * highest plus one and is never given again.
 */
export const newestPattern = <T extends { number: number }>(patterns: readonly T[]): T | undefined =>
  patterns.reduce<T | undefined>((newest, each) => (newest && newest.number > each.number ? newest : each), undefined);

/**
 * The code a buyer says on the telephone, the model's number and the bag's, «101-2», as the store shows it
 * beside the bag (task 11.4i).
 */
export const patternCode = (modelNumber: number, patternNumber: number) => `${modelNumber}-${patternNumber}`;

/** The copy of a photo that is sharp at `width` pixels, or its largest. */
export const photoAddress = (photo: { id: string; widths: readonly number[] }, width: number, kind: 'avif' | 'jpg') =>
  `/photos/${photo.id}/${photo.widths.find((each) => each >= width) ?? photo.widths.at(-1)}.${kind}`;

/** The colours a buyer finds a bag by in the store (ADR 0069), in their fixed order, as the store's filter shows them. */
export const colourFamilies = [
  'black',
  'white',
  'grey',
  'cream',
  'brown',
  'red',
  'orange',
  'yellow',
  'green',
  'blue',
  'navy',
  'pink',
  'purple',
] as const;

export type ColourFamily = (typeof colourFamilies)[number];

/** As many colours as the guess names, and the API takes: more would put a bag under every colour of its print. */
export const mostColours = 3;

/** As many prints as the API takes on a bag (ADR 0085), the same as its colours. */
export const mostPrints = 3;

/**
 * A bag's colours or prints with one put on or taken off (tasks 11.4j, 11.5d), as they were when it already is:
 * put on after the others, so the ones it keeps stay in their order, its colours the largest first, as the store
 * names the bag by them. Told on or off, not turned over, so a press can be made again on the list the save before
 * it left.
 */
export const withOne = <T>(chosen: readonly T[], one: T, on: boolean): T[] =>
  on && chosen.includes(one) ? [...chosen] : [...chosen.filter((each) => each !== one), ...(on ? [one] : [])];
