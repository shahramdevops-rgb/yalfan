import type { StoreBag } from '../catalog/catalog';
import { absoluteUrl } from '../i18n/alternates';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { fill } from '../i18n/numbers';
import { email, instagramHref, phoneNumber, postalCode } from '../shell/contact';
import { addressOf, bagPath, bagsPath, links } from '../shell/links';
import { pictureOf } from './share';

// What the pages say of themselves to a search engine in its own terms (schema.org, written as JSON-LD; task
// 11.6, ADR 0088). Only what the page itself shows, and only what the workshop has said: that a bag is in
// stock, a rating or a delivery time is never made up to fill a field.

const context = 'https://schema.org';

/** A page on the way to another: its name, and its path after the language, or none for the page itself. */
export interface Step {
  name: string;
  path?: string;
}

/**
 * The way to a page, «همهٔ کیف‌ها / کیف دوشی / الوند», which a search engine shows in place of its address. The
 * last is the page itself, which needs no address.
 */
export function wayTo(locale: Locale, steps: readonly Step[]) {
  return {
    '@context': context,
    '@type': 'BreadcrumbList',
    itemListElement: steps.map(({ name, path }, index) => ({
      '@type': 'ListItem',
      position: index + 1,
      name,
      item: path === undefined ? undefined : absoluteUrl(`/${locale}${path}`),
    })),
  };
}

/** The way to a bag's page: every bag, its group when it has one, the model. */
export function wayToBag(locale: Locale, words: Messages, bag: StoreBag) {
  return wayTo(locale, [
    { name: words.shell.all, path: bagsPath() },
    ...(bag.group ? [{ name: bag.group.name.text, path: bagsPath({ group: addressOf(bag.group) }) }] : []),
    { name: bag.name.text },
  ]);
}

/**
 * The model as a product with its price, one for all its bags as the page's one address is, with each bag's main
 * photo. Nothing for a model with no price, in Arabic and English none having any (ADR 0060 point 15): a search
 * engine takes a product only with a price or a review, and reports one without as an error.
 * Its bags as variants of it, each with an offer, are for a page they can be bought on (Phase 12); until then it is
 * said to be sold out once every bag of it is (ADR 0098).
 */
export function productOf(locale: Locale, words: Messages, bag: StoreBag, description: string) {
  if (bag.price === null) {
    return null;
  }
  const url = absoluteUrl(`/${locale}${bagPath(bag.number)}`);
  return {
    '@context': context,
    '@type': 'Product',
    name: fill(words.bag.title, { name: bag.name.text }),
    description,
    sku: String(bag.number),
    brand: { '@type': 'Brand', name: words.meta.brand },
    category: bag.group?.name.text,
    url,
    image: bag.patterns.flatMap(({ photos: [main] }) => (main ? [absoluteUrl(pictureOf(main).url)] : [])),
    offers: {
      '@type': 'Offer',
      price: bag.price,
      priceCurrency: 'IRR',
      url,
      availability: bag.patterns.every((pattern) => pattern.isSoldOut) ? `${context}/OutOfStock` : undefined,
    },
  };
}

/** The workshop, on the contact page: the ways to reach it that page shows (ADR 0077). */
export function workshopOf(locale: Locale, words: Messages) {
  return {
    '@context': context,
    '@type': 'Organization',
    name: words.meta.brand,
    description: words.meta.description,
    url: absoluteUrl(links.home(locale)),
    logo: absoluteUrl('/apple-icon.png'),
    telephone: phoneNumber,
    email,
    address: { '@type': 'PostalAddress', streetAddress: words.contact.addressText, postalCode, addressCountry: 'IR' },
    sameAs: [instagramHref],
  };
}

/**
 * The text of the script element it is written in. Each `<` is written as its code: a name or a description the
 * workshop typed could otherwise end the element and put markup of its own into the page.
 */
export function jsonLd(data: object): string {
  return JSON.stringify(data).replaceAll('<', '\\u003c');
}
