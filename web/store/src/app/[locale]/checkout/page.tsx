import type { Metadata } from 'next';
import Link from 'next/link';
import { redirect } from 'next/navigation';
import { BoughtPhotos } from '../../../cart/BoughtPhotos';
import { piecesIn, sellsIn } from '../../../cart/cart';
import { readCart } from '../../../cart/cookie';
import { totalOf } from '../../../cart/lines';
import { shownCart } from '../../../cart/shown';
import { TotalBox } from '../../../cart/TotalBox';
import { LoginSteps } from '../../../customer/LoginSteps';
import { LogOut } from '../../../customer/LogOut';
import { Mobile } from '../../../customer/Mobile';
import { readCustomer } from '../../../customer/session';
import { cartWords } from '../../../i18n/cart';
import { checkoutWords } from '../../../i18n/checkout';
import { currentLocale } from '../../../i18n/current';
import { messagesFor } from '../../../i18n/messages';
import { countIn } from '../../../i18n/numbers';
import { orderWords } from '../../../i18n/order';
import { OrderForm } from '../../../order/OrderForm';
import { OrderTotal } from '../../../order/OrderTotal';
import { postCostOf, postCostShown } from '../../../order/post';
import { links } from '../../../shell/links';
import { boxLink, textLink } from '../../../shell/linkStyles';

// Each visitor's own, as the cart is (ADR 0098 point 15).
export const metadata: Metadata = { title: checkoutWords.title, robots: { index: false } };

/** The page's heading, focused once he is logged in or out. */
const heading = 'checkout';

/**
 * «تکمیل خرید» (task 12.1, ADR 0099; task 12.2, ADR 0100): who he is, by a number and the code sent to it, then on the same page all
 * an order asks, beside what it comes to. Until the panel shows the orders (12.2e) no page leads here. With nothing to
 * buy it goes back to the cart, unless he is logged in and may have come to log out. In Arabic and English it leads to how
 * a bag is ordered in them, as the cart does.
 */
export default async function CheckoutPage() {
  const locale = await currentLocale();
  if (!sellsIn(locale)) {
    redirect(links.contact(locale));
  }
  const words = messagesFor(locale);
  const [cart, customer] = await Promise.all([readCart(), readCustomer()]);
  const { catalog, lines } = await shownCart(locale, cart);
  const total = totalOf(lines);
  if (total === null && customer === null) {
    redirect(links.cart(locale));
  }
  if (catalog.post === null) {
    throw new Error('The catalog of a language that sells says nothing of what the post costs.');
  }
  const bought = lines.filter(({ state }) => state === 'ready');
  const postCost = postCostOf(catalog.post, total ?? 0);
  return (
    <div className="wrap pt-[clamp(1.5rem,3.5vw,2.75rem)] pb-page-end">
      <h1 id={heading} tabIndex={-1} className="pb-5 display text-page-title leading-[1.3] outline-none">
        {checkoutWords.title}
      </h1>
      {customer ? (
        <>
          {/* Outside the order's form: logging out is a form of its own. */}
          <div className="flex flex-wrap items-center justify-between gap-x-6 border-t border-hair-strong py-3">
            <p className="text-pretty">
              <Mobile text={checkoutWords.loggedIn} mobile={customer.mobileNumber} />
            </p>
            <LogOut words={{ logOut: checkoutWords.logOut, failed: checkoutWords.errors.failed }} then={heading} />
          </div>
          {total === null ? (
            <Link href={links.bags(locale)} className={`${boxLink} mt-6`}>
              {words.home.seeAllBags}
            </Link>
          ) : (
            <OrderForm
              words={orderWords}
              formKey={crypto.randomUUID()}
              postCost={postCostShown(postCost)}
              then={heading}
            >
              <OrderTotal bought={bought} bagsTotal={total} postCost={postCost} words={words} />
            </OrderForm>
          )}
        </>
      ) : (
        total !== null && (
          <div className="grid items-start gap-x-[clamp(2rem,4.5vw,5rem)] gap-y-10 wide:grid-cols-[minmax(0,1.6fr)_minmax(19rem,1fr)]">
            <div className="border-t border-hair-strong pt-7">
              <LoginSteps words={checkoutWords} then={heading} />
            </div>
            <TotalBox total={total} locale={locale} words={words}>
              <div className="grid gap-4 border-t border-hair pt-5">
                <BoughtPhotos bought={bought} />
                <p className="flex flex-wrap items-center justify-between gap-x-4 text-sm text-ink-soft">
                  {countIn(locale, words.counts.bags, piecesIn(bought.map(({ line }) => line)))}
                  <Link href={links.cart(locale)} className={textLink}>
                    {cartWords.see}
                  </Link>
                </p>
              </div>
            </TotalBox>
          </div>
        )
      )}
    </div>
  );
}
