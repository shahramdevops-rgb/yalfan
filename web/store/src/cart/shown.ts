import { bagIn, catalogIn, type StoreCatalog } from '../catalog/catalog';
import type { Locale } from '../i18n/locales';
import type { CartLine } from './cart';
import { shownLines, type ShownLine } from './lines';

/** The cart's lines as the store sells their bags today, with the catalog they were read by. */
export async function shownCart(
  locale: Locale,
  cart: readonly CartLine[],
): Promise<{ catalog: StoreCatalog; lines: ShownLine[] }> {
  const catalog = await catalogIn(locale);
  const models = [...new Set(cart.map(({ number }) => number))];
  const bags = await Promise.all(models.map((number) => bagIn(catalog, locale, String(number))));
  return {
    catalog,
    lines: shownLines(
      cart,
      bags.filter((bag) => bag !== null),
    ),
  };
}
