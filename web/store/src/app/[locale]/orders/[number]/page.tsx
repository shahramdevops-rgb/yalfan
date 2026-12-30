import type { Metadata } from 'next';
import Link from 'next/link';
import { notFound, redirect } from 'next/navigation';
import type { ReactNode } from 'react';
import { piecesIn, sellsIn } from '../../../../cart/cart';
import { SewnLabel } from '../../../../cart/SewnLabel';
import { BagPhoto } from '../../../../catalog/BagPhoto';
import { Price } from '../../../../catalog/Price';
import { customerOf } from '../../../../customer/api';
import { LoginSteps } from '../../../../customer/LoginSteps';
import { Mobile } from '../../../../customer/Mobile';
import { readSession } from '../../../../customer/session';
import { cartWords } from '../../../../i18n/cart';
import { checkoutWords } from '../../../../i18n/checkout';
import { currentLocale } from '../../../../i18n/current';
import { dayIn } from '../../../../i18n/dates';
import { messagesFor, type Messages } from '../../../../i18n/messages';
import { codeIn, countIn, fill } from '../../../../i18n/numbers';
import { orderWords } from '../../../../i18n/order';
import type { OwnOrder } from '../../../../order/answer';
import { ownOrder } from '../../../../order/api';
import { Row } from '../../../../order/OrderTotal';
import { postCostShown, rial } from '../../../../order/post';
import { links } from '../../../../shell/links';
import { boxLink } from '../../../../shell/linkStyles';

interface OrderPageProps {
  params: Promise<{ number: string }>;
  searchParams: Promise<{ sent?: string | string[] }>;
}

/** The page's heading, focused once he is logged in. */
const heading = 'order';

/** The number an address names, or nothing: it is asked of the API as a number alone. */
const numberIn = (text: string) => (/^[1-9]\d{0,8}$/.test(text) ? Number(text) : null);

export async function generateMetadata({ params }: OrderPageProps): Promise<Metadata> {
  const { number } = await params;
  return { title: fill(orderWords.title, { n: codeIn('fa', number) }), robots: { index: false } };
}

/**
 * An order's own page (task 12.2, ADR 0100), where leaving it leads: that it is left, what happens next, its number to be said to
 * the workshop, what was bought at the prices of that moment, and where it goes. Read by the customer it is of alone:
 * whoever is not logged in is asked for his number here, and another's order is no page, as one there is not.
 */
export default async function OrderPage({ params, searchParams }: OrderPageProps) {
  const locale = await currentLocale();
  if (!sellsIn(locale)) {
    redirect(links.contact(locale));
  }
  const number = numberIn((await params).number);
  if (number === null) {
    notFound();
  }
  const secret = await readSession();
  const [customer, order] =
    secret === null ? [null, null] : await Promise.all([customerOf(secret), ownOrder(secret, number)]);
  const n = codeIn(locale, String(number));
  if (customer === null || order === 'loggedOut') {
    return (
      <Page title={fill(orderWords.title, { n })}>
        <div className="grid gap-6 border-t border-hair-strong pt-7">
          <p className="text-pretty text-ink-soft">{orderWords.logIn}</p>
          <LoginSteps words={checkoutWords} then={heading} />
        </div>
      </Page>
    );
  }
  if (order === null) {
    notFound();
  }
  const words = messagesFor(locale);
  const sentOtherwise = (await searchParams).sent === 'otherwise';
  return (
    <Page title={fill(order.status === 'new' ? orderWords.placed : orderWords.title, { n })}>
      <div className="grid items-start gap-x-[clamp(2rem,4.5vw,5rem)] gap-y-9 wide:grid-cols-[minmax(0,1.6fr)_minmax(19rem,1fr)]">
        <div className="grid gap-3 border-t border-hair-strong pt-6 text-pretty wide:col-start-1">
          <p className="max-w-[38rem] text-lg leading-[1.9]">
            <Mobile text={orderWords.states[order.status]} mobile={customer.mobileNumber} />
          </p>
          <p className={sentOtherwise ? 'max-w-[38rem] font-semibold' : 'text-ink-soft'}>
            {sentOtherwise ? orderWords.sentOtherwise : orderWords.ask}
          </p>
          <Link href={links.contact(locale)} className={`${boxLink} mt-2 justify-self-start`}>
            {words.shell.contact}
          </Link>
        </div>
        {/* On a phone right under what happens next; on a computer beside all of it. */}
        <SewnLabel className="wide:col-start-2 wide:row-span-2 wide:row-start-1">
          <dl className="grid gap-2.5">
            <Row name={orderWords.day}>{dayIn(order.placedAt)}</Row>
            <Row name={countIn(locale, words.counts.bags, piecesIn(order.bags.map(asLine)))}>
              {rial(order.bagsTotal)}
            </Row>
            <Row name={order.postCost === null ? orderWords.shipping : orderWords.methods.post}>
              {order.postCost === null ? (
                <span className="text-sm text-ink-soft">{orderWords.onReceipt}</span>
              ) : (
                postCostShown(order.postCost)
              )}
            </Row>
          </dl>
          <div className="flex flex-wrap items-baseline justify-between gap-x-4 border-t border-hair-strong pt-4">
            <span className="font-semibold">{orderWords.total}</span>
            <Price price={order.total} locale={locale} words={words.price} large />
          </div>
        </SewnLabel>
        <div className="wide:col-start-1">
          <section>
            <h2 className="pb-4 text-lg font-semibold">{orderWords.bags}</h2>
            <ul className="border-t border-hair-strong">
              {order.bags.map((bag) => (
                <BagRow key={`${bag.number}-${bag.key}-${bag.sizeName}`} bag={bag} words={words} />
              ))}
            </ul>
          </section>
          <Where order={order} />
        </div>
      </div>
    </Page>
  );
}

function Page({ title, children }: { title: string; children: ReactNode }) {
  return (
    <div className="wrap pt-[clamp(1.5rem,3.5vw,2.75rem)] pb-page-end">
      <h1 id={heading} tabIndex={-1} className="pb-5 display text-page-title leading-[1.3] outline-none">
        {title}
      </h1>
      {children}
    </div>
  );
}

type OrderBag = OwnOrder['bags'][number];

const asLine = ({ number, key, count }: OrderBag) => ({ number, key, size: null, count });

/** A bag as it was bought: by the name and at the price of that moment, its photo today's. */
function BagRow({ bag, words }: { bag: OrderBag; words: Messages }) {
  return (
    <li className="grid grid-cols-[4.5rem_minmax(0,1fr)] gap-x-4 border-b border-hair-strong py-4 last:border-b-0">
      <div className="aspect-[4/5] overflow-hidden rounded-thumb bg-tint">
        {bag.photo && <BagPhoto photo={bag.photo} sizes="72px" alt="" className="block size-full object-cover" />}
      </div>
      <div className="flex flex-wrap items-start justify-between gap-x-5 gap-y-2">
        <div className="grid gap-[0.1rem]">
          <h3 className="leading-[1.5] font-semibold wrap-break-word">{bag.name}</h3>
          <p className="flex flex-wrap gap-x-4 text-caption text-muted">
            {bag.sizeName && (
              <span>
                {words.bag.size}: {bag.sizeName}
              </span>
            )}
            <span>
              {words.bag.code}:{' '}
              <bdo dir="ltr" translate="no">
                {codeIn('fa', `${bag.number}-${bag.key}`)}
              </bdo>
            </span>
          </p>
        </div>
        <p className="ms-auto text-end leading-[1.6] font-semibold whitespace-nowrap text-olive">
          {rial(bag.amount)}
          {bag.count > 1 && (
            <span className="block text-caption font-normal text-muted">
              {fill(orderWords.countAndEach, {
                bags: countIn('fa', words.counts.bags, bag.count),
                each: fill(cartWords.each, { price: rial(bag.unitPrice) }),
              })}
            </span>
          )}
        </p>
      </div>
    </li>
  );
}

/** To whom, where and by what, to be looked over: what is wrong is said to the workshop. */
function Where({ order }: { order: OwnOrder }) {
  const part = (name: string, value: string | null) => (value ? [fill(orderWords.part, { name, value })] : []);
  const address = [
    order.city,
    order.address,
    ...part(orderWords.houseNumber, order.houseNumber),
    ...part(orderWords.unit, order.unit),
  ];
  return (
    <dl className="border-b border-hair-strong">
      <Detail name={orderWords.receiver}>
        <p>{order.receiverName ?? order.buyerName}</p>
        {order.receiverMobile && (
          <p>
            <Mobile text="{mobile}" mobile={order.receiverMobile} />
          </p>
        )}
      </Detail>
      <Detail name={orderWords.where}>
        <p>{address.join(orderWords.addressJoin)}</p>
        {order.postalCode && (
          <p>
            {orderWords.postalCode}{' '}
            <bdo dir="ltr" translate="no">
              {codeIn('fa', order.postalCode)}
            </bdo>
          </p>
        )}
      </Detail>
      <Detail name={orderWords.how}>
        <p>{orderWords.methods[order.method]}</p>
      </Detail>
      {order.isGift && (
        <Detail name={orderWords.giftMessage}>
          {order.giftMessage ? (
            <p className="whitespace-pre-line">{order.giftMessage}</p>
          ) : (
            <p className="text-ink-soft">{orderWords.giftNoMessage}</p>
          )}
        </Detail>
      )}
    </dl>
  );
}

function Detail({ name, children }: { name: string; children: ReactNode }) {
  return (
    <div className="grid gap-x-8 gap-y-1 border-t border-hair-strong py-4 wide:grid-cols-[8rem_1fr]">
      <dt className="font-semibold">{name}</dt>
      <dd className="grid gap-0.5 wrap-anywhere text-ink-soft">{children}</dd>
    </div>
  );
}
