import Link from 'next/link';
import type { Locale } from '../i18n/locales';

interface WordmarkProps {
  locale: Locale;
  /** The logo's own line under the name, in the page's language. */
  sub: string;
  /** Its name for a screen reader, in the page's language: the visible «Yalfan» is Latin. */
  label: string;
}

/**
 * The wordmark, as drawn: «Yalfan» in the logo's Latin serif, its line under it, and the gold
 * hairline of the logo's ring after the line. It opens the store's first page. Arabic script is
 * never letter-spaced, since spacing breaks its joins; the English line is spaced like the logo's.
 */
export function Wordmark({ locale, sub, label }: WordmarkProps) {
  return (
    <Link
      href={`/${locale}`}
      aria-label={label}
      className="inline-grid justify-items-start leading-none text-olive-deep"
    >
      <span dir="ltr" translate="no" className="font-wordmark text-[1.85rem] font-semibold tracking-[0.01em]">
        Yalfan
      </span>
      <span className="mt-[0.3rem] flex items-center gap-[0.45rem] text-mark-sub whitespace-nowrap text-olive after:h-px after:w-[0.9rem] after:bg-gold after:content-[''] en:ps-[0.32em] en:text-[0.5625rem] en:tracking-[0.32em]">
        {sub}
      </span>
    </Link>
  );
}
