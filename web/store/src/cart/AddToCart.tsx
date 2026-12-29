'use client';

import Link from 'next/link';
import { useEffect, useRef, type ReactNode } from 'react';
import { mainLink } from '../shell/linkStyles';
import { putInCart } from './actions';
import { useChange } from './useChange';

interface AddToCartProps {
  /** The bag and its size as the cart names it (`bagText`). */
  bag: string;
  /** Whether it is in the cart already, and whether the cart has no room for another bag. */
  inCart: boolean;
  full: boolean;
  /** The cart's address. */
  cart: string;
  words: { add: string; see: string; failed: string; full: string };
  /** What it costs, on a phone alone: over a computer's box it is in sight under the bag's name. */
  price: ReactNode;
  /** The bag's code and size, and how many are in the cart: read out when any of them changes. */
  children: ReactNode;
}

/**
 * Where a bag is put in the cart (task 11.7b, ADR 0098): the box that said «به زودی», with its code and size and the page's one
 * main button. Once the bag is in the cart the same button is the way to it, since that is what a buyer does next; how many is
 * chosen there. It stays at the foot of the screen while the bag's choices are above it, so the button is in reach from the
 * photo on, and settles in its place as the page reaches it. Its ground is the page's, as wide as a phone's screen, so
 * nothing passing behind shows at its corners or under it. The same box for every bag and size chosen, or its code, put in
 * place of another's, would not be read out.
 */
export function AddToCart({ bag, inCart, full, cart, words, price, children }: AddToCartProps) {
  const { send, changing, failed } = useChange(putInCart, bag);
  const see = useRef<HTMLAnchorElement>(null);
  const pressed = useRef<string | null>(null);
  const message = failed ? words.failed : full && !inCart ? words.full : undefined;

  // The button pressed is gone: the way on that took its place has the focus, not the top of the page.
  useEffect(() => {
    if (inCart && pressed.current === bag) {
      see.current?.focus({ preventScroll: true });
    }
    pressed.current = null;
  }, [inCart, bag]);

  return (
    <form
      action={putInCart}
      onSubmit={(event) => {
        // Pressed again before the answer: one bag, not two.
        if (changing) {
          event.preventDefault();
          return;
        }
        pressed.current = bag;
        send(event);
      }}
      data-buy-bar
      className="sticky bottom-0 z-10 -mx-(--pad) -mb-3 bg-canvas px-(--pad) pb-3 wide:mx-0 wide:px-0"
    >
      <input type="hidden" name="bag" value={bag} />
      <div className="flex flex-wrap items-center justify-between gap-x-4 gap-y-3 rounded-card border border-hair-strong px-4 py-3 wide:px-5 wide:py-[1.1rem]">
        <div className="min-w-0 flex-1">
          <div className="wide:hidden">{price}</div>
          <div role="status">{children}</div>
        </div>
        {inCart || full ? (
          <Link ref={see} href={cart} prefetch={false} className={mainLink}>
            {words.see}
          </Link>
        ) : (
          <button
            type="submit"
            aria-disabled={changing}
            className={`${mainLink} ${changing ? 'opacity-60 delay-150' : ''}`}
          >
            {words.add}
          </button>
        )}
        {message && (
          <p role="alert" className="basis-full text-sm text-pretty text-ink-soft">
            {message}
          </p>
        )}
      </div>
    </form>
  );
}
