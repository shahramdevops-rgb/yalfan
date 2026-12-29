import type { Metadata } from 'next';
import Link from 'next/link';
import { redirect } from 'next/navigation';
import { sellsIn } from '../../../cart/cart';
import { CartRow } from '../../../cart/CartRow';
import { readCart } from '../../../cart/cookie';
import { shownLines, totalOf } from '../../../cart/lines';
import { bagIn, catalogIn } from '../../../catalog/catalog';
import { Price } from '../../../catalog/Price';
import { cartWords } from '../../../i18n/cart';
import { currentLocale } from '../../../i18n/current';
import { messagesFor } from '../../../i18n/messages';
import { links } from '../../../shell/links';
import { boxLink, mainLink, textLink } from '../../../shell/linkStyles';

// Each visitor's own, so no search engine keeps it, and it has no other languages (ADR 0098).
export const metadata: Metadata = { title: cartWords.title, robots: { index: false } };

/** The page's heading, focused once a bag is taken out. */
const heading = 'cart';

/**
 * The cart (task 11.7b, ADR 0098): the bags put in it, each as the store sells it today, and what they cost together on the
 * workshop's own label. Until an order is left here (12.2) it ends in the way to the workshop, with each bag's code in
 * sight to be said. In Arabic and English, where the store has no cart, its address leads to the contact page, where
 * a bag is ordered in them: the language switch of a visitor's cart comes here.
 */
export default async function CartPage() {
  const locale = await currentLocale();
  if (!sellsIn(locale)) {
    redirect(links.contact(locale));
  }
  const words = messagesFor(locale);
  const lines = await readCart();
  const catalog = await catalogIn(locale);
  const models = [...new Set(lines.map(({ number }) => number))];
  const bags = await Promise.all(models.map((number) => bagIn(catalog, locale, String(number))));
  const shown = shownLines(
    lines,
    bags.filter((bag) => bag !== null),
  );
  const total = totalOf(shown);
  return (
    <div className="wrap pt-[clamp(1.5rem,3.5vw,2.75rem)] pb-page-end">
      <h1 id={heading} tabIndex={-1} className="pb-5 display text-page-title leading-[1.3] outline-none">
        {cartWords.title}
      </h1>
      {shown.length === 0 ? (
        <div className="grid justify-items-center gap-5 border-t border-hair-strong py-16 text-center text-ink-soft">
          <p>{cartWords.empty}</p>
          <Link href={links.bags(locale)} className={mainLink}>
            {words.home.seeAllBags}
          </Link>
        </div>
      ) : (
        <div className="grid items-start gap-x-[clamp(2rem,4.5vw,5rem)] gap-y-8 wide:grid-cols-[minmax(0,1.6fr)_minmax(19rem,1fr)]">
          <ul className="border-t border-hair-strong">
            {shown.map((each) => (
              <CartRow
                key={`${each.line.number}-${each.line.key}-${each.line.size}`}
                shown={each}
                locale={locale}
                words={words}
                heading={heading}
              />
            ))}
          </ul>
          {total === null ? (
            <Link href={links.bags(locale)} className={`${boxLink} justify-self-start`}>
              {words.home.seeAllBags}
            </Link>
          ) : (
            <div className="relative grid gap-5 rounded-thumb border border-hair bg-canvas px-7 py-7 shadow-lift before:pointer-events-none before:absolute before:inset-[7px] before:rounded-[0.3rem] before:border before:border-dashed before:border-gold/65 before:content-[''] wide:sticky wide:top-[calc(var(--header-height)+1.5rem)]">
              <div className="grid gap-1">
                {/* Read out as the number of a bag changes it. */}
                <div role="status" className="flex flex-wrap items-baseline justify-between gap-x-4">
                  <span className="font-semibold">{cartWords.total}</span>
                  <Price price={total} locale={locale} words={words.price} large />
                </div>
                <p className="text-sm text-pretty text-muted">
                  {cartWords.shipping}{' '}
                  <Link href={links.terms(locale)} className={textLink}>
                    {cartWords.shippingLink}
                  </Link>
                </p>
              </div>
              <p className="border-t border-hair pt-4 text-sm text-pretty text-ink-soft">{cartWords.order}</p>
              <Link href={links.contact(locale)} className={mainLink}>
                {words.shell.contact}
              </Link>
            </div>
          )}
        </div>
      )}
    </div>
  );
}
