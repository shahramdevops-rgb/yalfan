// Which photos belong together on a model's page, kept apart from the components so it is tested
// without a browser (ADR 0067).

/** A fabric and colour of a model: what a buyer sees as one bag, in every size. */
export interface Pattern {
  fabricId: string;
  colourId: string;
}

/** One, as the model's page heads its photos. */
export interface NamedPattern extends Pattern {
  /** «برزنت مشکی». */
  name: string;
  /** Whether a bag in it is still made: the store shows no other (ADR 0060). */
  isActive: boolean;
}

interface Option {
  id: string;
  name: string;
  isActive: boolean;
}

interface Bag {
  fabric: Option;
  colour: Option;
  isActive: boolean;
}

/** The heaviest file the API takes; asked here first, so a video chosen by mistake is not sent for nothing. */
export const maxPhotoBytes = 25 * 1024 * 1024;

/** The kinds of picture the API reads. An iPhone gives a JPEG in place of its own kind when asked for these. */
export const photoTypes = 'image/jpeg,image/png,image/webp';

export const patternKey = ({ fabricId, colourId }: Pattern) => `${fabricId}/${colourId}`;

/** The photos of one fabric and colour, in the order the API answered. */
export const photosOf = <T extends Pattern>(photos: readonly T[], pattern: Pattern): T[] =>
  photos.filter((photo) => patternKey(photo) === patternKey(pattern));

/**
 * The fabrics and colours of a model that take photos, in the order its bags were added: those still
 * made, and those no longer made that have photos from before, so they can still be taken off.
 */
export function patternsOf(bags: readonly Bag[], photos: readonly Pattern[]): NamedPattern[] {
  const patterns = new Map<string, NamedPattern>();
  for (const { fabric, colour, isActive } of bags) {
    const pattern = { fabricId: fabric.id, colourId: colour.id };
    const key = patternKey(pattern);
    patterns.set(key, {
      ...pattern,
      name: `${fabric.name} ${colour.name}`,
      isActive: (patterns.get(key)?.isActive ?? false) || (isActive && fabric.isActive && colour.isActive),
    });
  }

  return [...patterns.values()].filter((pattern) => pattern.isActive || photosOf(photos, pattern).length > 0);
}

/** The copy of a photo that is sharp at `width` pixels, or its largest. */
export const photoAddress = (photo: { id: string; widths: readonly number[] }, width: number, kind: 'avif' | 'jpg') =>
  `/photos/${photo.id}/${photo.widths.find((each) => each >= width) ?? photo.widths.at(-1)}.${kind}`;
