import type { Metadata } from 'next';
import { photoUrl, type StorePhoto } from '../catalog/photos';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';

// What a messenger shows of a link sent to someone (Open Graph; task 11.6, ADR 0088): a bag is sent from one
// buyer to another, so its link opens with its own photo and name.

/** A language as Open Graph writes it, which knows none without a country. */
const openGraphLocales: Record<Locale, string> = { fa: 'fa_IR', ar: 'ar_AR', en: 'en_US' };

/**
 * Wide enough for a phone's whole screen and for Google, and light: a messenger gives up on a heavy picture
 * (WhatsApp past some hundred kilobytes).
 */
const pictureWidth = 1080;

/**
 * A photo for a reader outside the store, a messenger or a search engine: one file, in JPEG, which each of them
 * reads, at most `pictureWidth` wide.
 */
export function pictureOf(photo: StorePhoto) {
  const width = photo.widths.filter((each) => each <= pictureWidth).at(-1) ?? Math.min(...photo.widths);
  return {
    url: photoUrl(photo, width, 'jpg'),
    width,
    height: Math.round((photo.height * width) / photo.width),
    type: 'image/jpeg',
  };
}

/**
 * A page as a messenger shows its link, with a photo when there is one. Next.js adds the page's own title and
 * description. No address of its own (`og:url`): a messenger that is given one reads that page instead, and a
 * link to a model's second bag would show its first, the model's one address for a search engine.
 */
export function sharedAs(locale: Locale, words: Messages, photo: StorePhoto | undefined): Metadata['openGraph'] {
  return {
    type: 'website',
    siteName: words.meta.brand,
    locale: openGraphLocales[locale],
    images: photo ? [pictureOf(photo)] : undefined,
  };
}
