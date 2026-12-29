import Link from 'next/link';
import type { ReactNode } from 'react';
import { mainLink } from '../shell/linkStyles';

interface HowToOrderProps {
  /** Why the bag is not put in a cart, or simply how it is ordered, and what to do. */
  title: string;
  text: string;
  /** The way to the contact page, and its words. */
  href: string;
  contact: string;
  /** The bag's code and size (BagCode). */
  children: ReactNode;
}

/**
 * How a bag is ordered from the workshop, where it cannot be put in the cart (task 11.7b, ADR 0098): in Arabic and English, whose
 * pages sell none, one with no price typed, and one sold out. As drawn in the second look (task 11.4f): a box edged with a
 * hairline, with the way to the workshop as the page's one main button, rather than a button to buy that does nothing,
 * which reads as broken.
 */
export function HowToOrder({ title, text, href, contact, children }: HowToOrderProps) {
  return (
    <div className="flex flex-wrap items-center justify-between gap-x-6 gap-y-4 rounded-card border border-hair-strong px-5 py-[1.1rem]">
      <div className="grid gap-1">
        <p className="font-semibold">{title}</p>
        <p className="text-sm text-pretty text-muted">{text}</p>
        <p role="status" className="mt-1">
          {children}
        </p>
      </div>
      <Link href={href} className={mainLink}>
        {contact}
      </Link>
    </div>
  );
}
