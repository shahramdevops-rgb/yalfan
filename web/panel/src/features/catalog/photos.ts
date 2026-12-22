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
