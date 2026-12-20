import Link from 'next/link';
import type { ReactNode } from 'react';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { fill, numberIn } from '../i18n/numbers';
import { links } from '../shell/links';
import { textLink } from '../shell/linkStyles';
import { queryOf, relOf, type Choice, type ListPage } from './choice';

interface PagerProps extends Pick<ListPage, 'page' | 'pages'> {
  locale: Locale;
  words: Messages['list'];
  choice: Choice;
}

/** The way through a list longer than a page: links, so a search engine reaches every bag too. */
export function Pager({ page, pages, locale, words, choice }: PagerProps) {
  const to = (wanted: number, children: ReactNode) => {
    const query = queryOf(choice, wanted);
    return (
      <Link href={links.bags(locale, query)} prefetch={false} rel={relOf(query)} className={`${textLink} py-2`}>
        {children}
      </Link>
    );
  };
  return (
    <nav
      aria-label={words.pages}
      className="mt-[clamp(2.5rem,5vw,4rem)] grid grid-cols-[1fr_auto_1fr] items-baseline gap-4 border-t border-hair pt-6 text-sm"
    >
      <span>{page > 1 && to(page - 1, words.previous)}</span>
      <span className="text-caption text-muted">
        {fill(words.page, { page: numberIn(locale, page), pages: numberIn(locale, pages) })}
      </span>
      <span className="text-end">{page < pages && to(page + 1, words.next)}</span>
    </nav>
  );
}
