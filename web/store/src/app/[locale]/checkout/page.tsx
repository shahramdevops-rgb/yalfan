import type { Metadata } from 'next';
import Link from 'next/link';
import { redirect } from 'next/navigation';
import { piecesIn, sellsIn } from '../../../cart/cart';
import { readCart } from '../../../cart/cookie';
import { shownLines, totalOf } from '../../../cart/lines';
import { TotalBox } from '../../../cart/TotalBox';
import { BagPhoto } from '../../../catalog/BagPhoto';
import { bagIn, catalogIn } from '../../../catalog/catalog';
import { LoginSteps } from '../../../customer/LoginSteps';
import { LogOut } from '../../../customer/LogOut';
import { Mobile } from '../../../customer/Mobile';
import { readCustomer } from '../../../customer/session';
import { cartWords } from '../../../i18n/cart';
import { checkoutWords } from '../../../i18n/checkout';
import { currentLocale } from '../../../i18n/current';
import { messagesFor } from '../../../i18n/messages';
import { countIn } from '../../../i18n/numbers';
import { links } from '../../../shell/links';
import { boxLink, mainLink, textLink } from '../../../shell/linkStyles';

// Each visitor's own, as the cart is (ADR 0098 point 15).
export const metadata: Metadata = { title: checkoutWords.title, robots: { index: false } };

/** The page's heading, focused once he is logged in or out. */
const heading = 'checkout';

/** How many of the bags stand in the box, in one row. */
const mostPhotos = 4;

/**
 * «تکمیل خرید» (task 12.1, ADR 0099): the one page of the store that asks who a visitor is, by a number and the code sent to
 * it. What comes after, where the bags go and the order, is 12.2's; until the payment is there no page leads here (ADR 0098
 * point 14). With nothing to buy it goes back to the cart, unless he is logged in and may have come to log out. In Arabic
 * and English it leads to how a bag is ordered in them, as the cart does.
 */
export default async function CheckoutPage() {
  const locale = await currentLocale();
  if (!sellsIn(locale)) {
    redirect(links.contact(locale));
  }
  const words = messagesFor(locale);
  const [lines, customer] = await Promise.all([readCart(), readCustomer()]);
  const catalog = await catalogIn(locale);
  const models = [...new Set(lines.map(({ number }) => number))];
  const bags = await Promise.all(models.map((number) => bagIn(catalog, locale, String(number))));
  const shown = shownLines(
    lines,
    bags.filter((bag) => bag !== null),
  );
  const total = totalOf(shown);
  if (total === null && customer === null) {
    redirect(links.cart(locale));
  }
  const bought = shown.filter(({ state }) => state === 'ready');
  const photos = bought.flatMap(({ pattern }) => pattern?.photos.slice(0, 1) ?? []).slice(0, mostPhotos);
  return (
    <div className="wrap pt-[clamp(1.5rem,3.5vw,2.75rem)] pb-page-end">
      <h1 id={heading} tabIndex={-1} className="pb-5 display text-page-title leading-[1.3] outline-none">
        {checkoutWords.title}
      </h1>
      <div className="grid items-start gap-x-[clamp(2rem,4.5vw,5rem)] gap-y-10 wide:grid-cols-[minmax(0,1.6fr)_minmax(19rem,1fr)]">
        <div className="border-t border-hair-strong pt-7">
          {customer ? (
            <div className="grid max-w-[26rem] gap-5">
              <div className="flex flex-wrap items-center justify-between gap-x-6">
                <p className="text-pretty">
                  <Mobile text={checkoutWords.loggedIn} mobile={customer.mobileNumber} />
                </p>
                <LogOut words={{ logOut: checkoutWords.logOut, failed: checkoutWords.errors.failed }} then={heading} />
              </div>
              <p className="text-pretty text-ink-soft">{checkoutWords.order}</p>
              <Link href={links.contact(locale)} className={mainLink}>
                {words.shell.contact}
              </Link>
            </div>
          ) : (
            <LoginSteps words={checkoutWords} then={heading} />
          )}
        </div>
        {total === null ? (
          <Link href={links.bags(locale)} className={`${boxLink} justify-self-start`}>
            {words.home.seeAllBags}
          </Link>
        ) : (
          <TotalBox total={total} locale={locale} words={words}>
            <div className="grid gap-4 border-t border-hair pt-5">
              {/* The bags themselves, told by the cart's own page to one who cannot see them. */}
              {photos.length > 0 && (
                <div aria-hidden="true" className="grid grid-cols-4 gap-2.5">
                  {photos.map((photo) => (
                    <BagPhoto
                      key={photo.id}
                      photo={photo}
                      sizes="88px"
                      alt=""
                      className="block aspect-[4/5] w-full rounded-thumb bg-tint object-cover"
                    />
                  ))}
                </div>
              )}
              <p className="flex flex-wrap items-center justify-between gap-x-4 text-sm text-ink-soft">
                {countIn(locale, words.counts.bags, piecesIn(bought.map(({ line }) => line)))}
                <Link href={links.cart(locale)} className={textLink}>
                  {cartWords.see}
                </Link>
              </p>
            </div>
          </TotalBox>
        )}
      </div>
    </div>
  );
}
