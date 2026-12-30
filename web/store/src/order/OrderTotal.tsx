import Link from 'next/link';
import type { ReactNode } from 'react';
import { BoughtPhotos } from '../cart/BoughtPhotos';
import { piecesIn } from '../cart/cart';
import type { ShownLine } from '../cart/lines';
import { SewnLabel } from '../cart/SewnLabel';
import { Price } from '../catalog/Price';
import { cartWords } from '../i18n/cart';
import { firstLocale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { countIn } from '../i18n/numbers';
import { orderWords } from '../i18n/order';
import { links } from '../shell/links';
import { textLink } from '../shell/linkStyles';
import { shownFields } from './answer';
import { PlaceButton } from './PlaceButton';
import { postCostShown, rial } from './post';

interface OrderTotalProps {
  /** The bags of the cart that can be bought, and what they cost together. */
  bought: readonly ShownLine[];
  bagsTotal: number;
  /** What the post costs for them, nothing when it is free. */
  postCost: number;
  words: Messages;
}

/**
 * What he pays the workshop, on its own label: the bags, the sending, and the two together, both by the post and without it, of
 * which the way he chose shows one (`on-receipt`). The same figures go with the form, unseen: an order is left at what is
 * said here or not at all.
 */
export function OrderTotal({ bought, bagsTotal, postCost, words }: OrderTotalProps) {
  const lines = bought.map(({ line }) => line);
  return (
    <SewnLabel>
      {Object.entries(shownFields({ bags: lines, bagsTotal, postCost })).map(([name, value]) => (
        <input key={name} type="hidden" name={name} value={value} />
      ))}
      <BoughtPhotos bought={bought} />
      <dl className="grid gap-2.5">
        <Row
          name={
            <>
              {countIn(firstLocale, words.counts.bags, piecesIn(lines))}
              <Link href={links.cart(firstLocale)} className={`${textLink} ms-4 text-sm font-normal`}>
                {cartWords.see}
              </Link>
            </>
          }
        >
          {rial(bagsTotal)}
        </Row>
        <Row name={orderWords.methods.post} shown="flex on-receipt:hidden">
          {postCostShown(postCost)}
        </Row>
        <Row name={orderWords.shipping} shown="hidden on-receipt:flex">
          <span className="text-sm text-ink-soft">{orderWords.onReceipt}</span>
        </Row>
      </dl>
      {/* Read out as the way of sending changes it. */}
      <div
        role="status"
        className="flex flex-wrap items-baseline justify-between gap-x-4 border-t border-hair-strong pt-4"
      >
        <span className="font-semibold">{orderWords.total}</span>
        <div className="on-receipt:hidden">
          <Price price={bagsTotal + postCost} locale={firstLocale} words={words.price} large />
        </div>
        <div className="hidden on-receipt:block">
          <Price price={bagsTotal} locale={firstLocale} words={words.price} large />
        </div>
      </div>
      <PlaceButton name={orderWords.place} />
      <p className="text-sm text-pretty text-ink-soft">
        {orderWords.next}{' '}
        <Link href={links.terms(firstLocale)} className={textLink}>
          {orderWords.terms}
        </Link>
      </p>
    </SewnLabel>
  );
}

/** One line of a label: what it is and what it costs. */
export function Row({ name, shown = 'flex', children }: { name: ReactNode; shown?: string; children: ReactNode }) {
  return (
    <div className={`${shown} items-baseline justify-between gap-x-4`}>
      <dt className="font-medium">{name}</dt>
      <dd className="text-end whitespace-nowrap">{children}</dd>
    </div>
  );
}
