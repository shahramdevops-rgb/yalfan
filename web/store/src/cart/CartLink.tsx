import Link from 'next/link';
import { cartWords } from '../i18n/cart';
import type { Locale } from '../i18n/locales';
import { fill, numberIn } from '../i18n/numbers';
import { Icon } from '../shell/Icon';
import { links } from '../shell/links';

/** The way to the cart, at the end of the header at every width: its sign, with how many are in it once there are any. */
export function CartLink({ locale, pieces }: { locale: Locale; pieces: number }) {
  const n = numberIn(locale, pieces);
  return (
    <Link
      href={links.cart(locale)}
      prefetch={false}
      aria-label={pieces > 0 ? fill(cartWords.withPieces, { n }) : cartWords.title}
      className="relative -me-2 inline-grid size-11 flex-none place-items-center rounded-full text-ink transition-colors duration-300 ease-store hover:bg-canvas-deep"
    >
      <Icon name="cart" />
      {pieces > 0 && (
        <span
          aria-hidden="true"
          className="absolute end-0.5 top-0.5 grid h-[1.15rem] min-w-[1.15rem] place-items-center rounded-full bg-accent px-1 text-[0.7rem] leading-none font-semibold text-on-accent"
        >
          {n}
        </span>
      )}
    </Link>
  );
}
