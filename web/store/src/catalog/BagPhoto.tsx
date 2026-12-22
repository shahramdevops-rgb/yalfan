import { fallbackOf, photoUrl, srcSetOf, type StorePhoto } from './photos';

interface BagPhotoProps {
  photo: StorePhoto;
  /** How wide the page shows it (photos.ts), so the browser asks for the smallest file that fills it. */
  sizes: string;
  /**
   * Its words for one who cannot see it: the bag's names (ADR 0067 point 5), or none where a link beside
   * it already says them, so they are not read twice.
   */
  alt: string;
  /** Among the first things a page shows: asked for at once, and before the rest. */
  eager?: boolean;
  className?: string;
}

/**
 * A bag's photo, in AVIF for a browser that reads it and in JPEG for one that does not (ADR 0067 point
 * 13), in the width the page shows it. Its own size is given, so the browser keeps its place before it
 * arrives. A plain `<img>` and not Next.js's: the API made every size when the photo came (ADR 0067),
 * and Next.js's image server would make them again, on the store's server, for each one asked (ADR 0068).
 */
export function BagPhoto({ photo, sizes, alt, eager = false, className }: BagPhotoProps) {
  return (
    <picture>
      <source type="image/avif" srcSet={srcSetOf(photo, 'avif')} sizes={sizes} />
      <img
        src={fallbackOf(photo)}
        srcSet={srcSetOf(photo, 'jpg')}
        sizes={sizes}
        width={photo.width}
        height={photo.height}
        alt={alt}
        loading={eager ? 'eager' : 'lazy'}
        fetchPriority={eager ? 'high' : undefined}
        decoding="async"
        className={className}
      />
    </picture>
  );
}

/** An image of nothing: what a phone gets where only a mouse would see a photo. */
const nothing = 'data:image/gif;base64,R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7';

/**
 * A card's second photo, shown under the pointer (ADR 0064 point 11). Only a screen with a pointer that
 * hovers asks for it: a phone, which has none, gets an image of nothing and downloads no photo it would
 * never see.
 */
export function HoverPhoto({ photo, sizes, className }: Pick<BagPhotoProps, 'photo' | 'sizes' | 'className'>) {
  return (
    <picture>
      <source media="(hover: hover)" type="image/avif" srcSet={srcSetOf(photo, 'avif')} sizes={sizes} />
      <source media="(hover: hover)" type="image/jpeg" srcSet={srcSetOf(photo, 'jpg')} sizes={sizes} />
      <img
        src={nothing}
        width={photo.width}
        height={photo.height}
        alt=""
        loading="lazy"
        decoding="async"
        className={className}
      />
    </picture>
  );
}

/**
 * A cloth's small circle on a card: a square from the middle of that bag's own photo, near enough to its
 * cloth, until the workshop has a photo of the cloth itself (docs/ROADMAP.md, 11.4g). The smallest
 * file, which is many times the circle's size even on a sharp phone's screen.
 */
export function ClothPhoto({ photo, className }: Pick<BagPhotoProps, 'photo' | 'className'>) {
  const smallest = Math.min(...photo.widths);
  return (
    <picture>
      <source type="image/avif" srcSet={photoUrl(photo, smallest, 'avif')} />
      <img
        src={photoUrl(photo, smallest, 'jpg')}
        width={photo.width}
        height={photo.height}
        alt=""
        loading="lazy"
        decoding="async"
        className={className}
      />
    </picture>
  );
}
