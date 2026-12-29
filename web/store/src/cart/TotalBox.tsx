import Link from 'next/link';
import type { ReactNode } from 'react';
import { Price } from '../catalog/Price';
import { cartWords } from '../i18n/cart';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { links } from '../shell/links';
import { textLink } from '../shell/linkStyles';

interface TotalBoxProps {
  /** What the bags that can be bought cost together, in Rial (`totalOf`). */
  total: number;
  locale: Locale;
  words: Messages;
  /** What is done from here, under the total. */
  children: ReactNode;
}

/** What the cart comes to, on the workshop's own label with its stitched line: in the cart, and beside buying it. */
export function TotalBox({ total, locale, words, children }: TotalBoxProps) {
  return (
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
      {children}
    </div>
  );
}
