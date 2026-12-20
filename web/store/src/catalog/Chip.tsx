import Link from 'next/link';
import type { ReactNode } from 'react';
import type { Locale } from '../i18n/locales';
import { links, type ListQuery } from '../shell/links';
import { relOf } from './choice';
import { Pending } from './Pending';

interface ChipProps {
  /** The list it leads to. */
  to: ListQuery;
  locale: Locale;
  /** Chosen already, in a list's filters. */
  chosen?: boolean;
  /** On a band in the store's colour it fills with the band's light under the pointer. */
  onBand?: boolean;
  /** The page stays where it is when the list under it changes. */
  stay?: boolean;
  children: ReactNode;
}

/**
 * A group or a colour to choose, as a link and not a button: the choice is in the address, so it works
 * with no script, opens in a new tab and can be sent to someone. The router then changes the list in
 * place and keeps the focus on it. Not fetched ahead: a list may offer tens of them.
 */
export function Chip({ to, locale, chosen = false, onBand = false, stay = false, children }: ChipProps) {
  const look = chosen
    ? 'border-accent bg-accent text-on-accent'
    : `border-hair-strong text-ink-soft ${onBand ? 'hover:bg-on-accent hover:text-accent' : 'hover:border-ink hover:text-ink'}`;
  return (
    <Link
      href={links.bags(locale, to)}
      prefetch={false}
      scroll={!stay}
      rel={relOf(to)}
      aria-current={chosen ? 'true' : undefined}
      className={`inline-flex min-h-9 items-center rounded-full border px-4 py-1 text-caption transition-colors duration-300 ease-store ${look}`}
    >
      <Pending>{children}</Pending>
    </Link>
  );
}
