import Link from 'next/link';
import type { ReactNode } from 'react';
import type { Locale } from '../i18n/locales';
import { links, type ListQuery } from '../shell/links';
import { relOf } from './choice';
import { Pending } from './Pending';

interface ChoiceLinkProps {
  href: string;
  /** Chosen already. */
  chosen?: boolean;
  /** On a band in the store's colour it fills with the band's light under the pointer. */
  onBand?: boolean;
  /** Not a choice but a way to take them off: an outline, as the second look's `.btn--outline`. */
  outlined?: boolean;
  /** The page stays where it is when what it shows changes. */
  stay?: boolean;
  /** Takes the place of the address before it, so Back leaves the page rather than undoing the choice. */
  replace?: boolean;
  rel?: string;
  /** A small round picture at its start, the bag it chooses (task 11.4i): the pill's start then hugs it. */
  picture?: ReactNode;
  children: ReactNode;
}

/**
 * One of a few things to choose, as a link and not a button: the choice is in the address, so it works
 * with no script, opens in a new tab and can be sent to someone. The router then changes the page in
 * place and keeps the focus on it. Not fetched ahead: a page may offer tens of them.
 */
export function ChoiceLink({
  href,
  chosen = false,
  onBand = false,
  outlined = false,
  stay = false,
  replace = false,
  rel,
  picture,
  children,
}: ChoiceLinkProps) {
  // On the cream of the page, as on the tint of the list's filters, an unchosen one is a pill of the cream
  // (the second look); on the band, an outline.
  const look = outlined
    ? 'border-hair-strong text-ink hover:border-olive hover:bg-canvas'
    : chosen
      ? 'border-accent bg-accent text-on-accent'
      : `border-hair-strong text-ink-soft ${onBand ? 'hover:bg-on-accent hover:text-accent' : 'bg-canvas hover:border-olive hover:text-ink'}`;
  return (
    <Link
      href={href}
      prefetch={false}
      scroll={!stay}
      replace={replace}
      rel={rel}
      aria-current={chosen ? 'true' : undefined}
      className={`inline-flex min-h-9 items-center gap-2 rounded-full border py-1 pe-4 text-caption transition-colors duration-300 ease-store ${picture ? 'ps-1' : 'ps-4'} ${look}`}
    >
      {picture}
      <Pending>{children}</Pending>
    </Link>
  );
}

interface ChipProps extends Pick<ChoiceLinkProps, 'chosen' | 'onBand' | 'stay' | 'children'> {
  /** The list it leads to. */
  to: ListQuery;
  locale: Locale;
}

/** A group, a print or a colour to choose, leading to the list of its bags. */
export function Chip({ to, locale, ...rest }: ChipProps) {
  return <ChoiceLink href={links.bags(locale, to)} rel={relOf(to)} {...rest} />;
}
