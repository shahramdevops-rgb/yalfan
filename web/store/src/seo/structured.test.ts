import { describe, expect, it } from 'vitest';
import type { StoreBag, StoreTag } from '../catalog/catalog';
import type { StorePhoto } from '../catalog/photos';
import { locales } from '../i18n/locales';
import { messagesFor } from '../i18n/messages';
import { pictureOf, sharedAs } from './share';
import { jsonLd, productOf, wayTo, wayToBag, workshopOf } from './structured';

const photo = (id: string, widths = [360, 540, 720, 1080, 1440, 1600]): StorePhoto => ({
  id,
  width: 1600,
  height: 2000,
  widths,
});

const hand: StoreTag = { number: 1, word: 'handbags', name: { text: 'کیف دستی', lang: 'fa' } };
const bag: StoreBag = {
  number: 109,
  name: { text: 'الوند', lang: 'fa' },
  description: null,
  group: hand,
  price: 38_000_000,
  measures: null,
  sizes: [],
  patterns: [
    { key: 1, fabric: null, colours: ['navy'], isSoldOut: false, photos: [photo('a'), photo('b')] },
    { key: 2, fabric: null, colours: [], isSoldOut: true, photos: [photo('c')] },
  ],
};
const fa = messagesFor('fa');

describe('a model as a product, for a search engine', () => {
  it('has its name, its price in Rial, its one address and each bag’s main photo', () => {
    expect(productOf('fa', fa, bag, 'ساکی جادار.')).toEqual({
      '@context': 'https://schema.org',
      '@type': 'Product',
      name: 'الوند، کیف پارچه‌ای',
      description: 'ساکی جادار.',
      sku: '109',
      brand: { '@type': 'Brand', name: 'یلفان' },
      category: 'کیف دستی',
      url: 'https://yalfan.ir/fa/bags/109',
      image: ['https://yalfan.ir/photos/a/1080.jpg', 'https://yalfan.ir/photos/c/1080.jpg'],
      offers: {
        '@type': 'Offer',
        price: 38_000_000,
        priceCurrency: 'IRR',
        url: 'https://yalfan.ir/fa/bags/109',
      },
    });
  });

  it('is not one without a price, which a search engine would report as an error', () => {
    expect(productOf('fa', fa, { ...bag, price: null }, '')).toBeNull();
  });

  it('is sold out once every bag of it is, and not for one', () => {
    const patterns = bag.patterns.map((pattern) => ({ ...pattern, isSoldOut: true }));
    expect(productOf('fa', fa, { ...bag, patterns }, '')!.offers.availability).toBe('https://schema.org/OutOfStock');
    expect(productOf('fa', fa, bag, '')!.offers.availability).toBeUndefined();
  });

  it('never says what the workshop has not: no stock, no rating, no delivery', () => {
    expect(jsonLd(productOf('fa', fa, bag, '')!)).not.toMatch(/availability|aggregateRating|review|shipping/i);
  });
});

describe('the way to a page', () => {
  it('names each step in order with its whole address, but for the page itself', () => {
    expect(wayToBag('fa', fa, bag).itemListElement).toEqual([
      { '@type': 'ListItem', position: 1, name: 'همهٔ کیف‌ها', item: 'https://yalfan.ir/fa/bags' },
      { '@type': 'ListItem', position: 2, name: 'کیف دستی', item: 'https://yalfan.ir/fa/bags?group=handbags-1' },
      { '@type': 'ListItem', position: 3, name: 'الوند', item: undefined },
    ]);
    expect(wayTo('en', [{ name: 'Home', path: '' }, { name: 'All bags' }]).itemListElement[0]?.item).toBe(
      'https://yalfan.ir/en',
    );
  });

  it('has two steps at least, as a search engine asks, for a bag in no group too', () => {
    const steps = wayToBag('fa', fa, { ...bag, group: null }).itemListElement;
    expect(steps.map((step) => step.name)).toEqual(['همهٔ کیف‌ها', 'الوند']);
  });
});

describe('the workshop', () => {
  it.each(locales)('is reached as the contact page says (%s)', (locale) => {
    const words = messagesFor(locale);
    expect(workshopOf(locale, words)).toMatchObject({
      name: words.meta.brand,
      url: `https://yalfan.ir/${locale}`,
      telephone: '+989124250954',
      address: { streetAddress: words.contact.addressText, addressCountry: 'IR' },
    });
  });
});

describe('the text of the script element', () => {
  it('cannot be ended by what the workshop typed', () => {
    const typed = '</script><script>alert(1)</script><!--';
    const text = jsonLd({ name: typed });
    expect(text).not.toContain('<');
    expect(JSON.parse(text)).toEqual({ name: typed });
  });
});

describe('a link sent to someone', () => {
  it('shows a photo in JPEG at a phone’s width, or the widest it has', () => {
    expect(pictureOf(photo('a'))).toEqual({
      url: '/photos/a/1080.jpg',
      width: 1080,
      height: 1350,
      type: 'image/jpeg',
    });
    expect(pictureOf(photo('a', [360, 540, 800])).url).toBe('/photos/a/800.jpg');
    expect(pictureOf(photo('a', [1200])).url).toBe('/photos/a/1200.jpg');
  });

  it('shows none where there is none, and names no address that would open another bag', () => {
    const shared = sharedAs('fa', fa, undefined);
    expect(shared).toEqual({ type: 'website', siteName: 'یلفان', locale: 'fa_IR', images: undefined });
    expect(sharedAs('en', messagesFor('en'), photo('a'))).not.toHaveProperty('url');
  });
});
