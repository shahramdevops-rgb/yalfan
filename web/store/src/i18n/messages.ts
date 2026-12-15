import { ar } from './ar';
import { en } from './en';
import { fa } from './fa';
import type { Locale } from './locales';

/**
 * Every word the store's pages show, one file per language (CLAUDE.md: no text in a component). The
 * words are the drawing's (docs/design/store.md), placeholders until the workshop writes its own
 * (1405/09/24: «همه رو خودمون مینوسیم»); the Arabic was written without a native reader and is
 * read by one before the store goes public (11.7). Each file must fill every field, so a word
 * missing in one language fails the build instead of showing a hole.
 */
export interface Messages {
  /** The page's title and description, for a browser's tab and a search engine. */
  meta: { brand: string; title: string; description: string };
  shell: {
    /** The thin line above the header. */
    made: string;
    /** The line under the wordmark, the logo's own («FABRIC BAGS»). */
    sub: string;
    /** The wordmark's name for a screen reader: it opens the store's first page. */
    home: string;
    skip: string;
    nav: string;
    all: string;
    story: string;
    contact: string;
    menu: string;
    close: string;
    language: string;
    shop: string;
    brandLine: string;
    copyright: string;
  };
  home: { headline: string; lead: string };
  notFound: { title: string; text: string; back: string };
  error: { title: string; text: string; retry: string };
}

const messages: Record<Locale, Messages> = { fa, ar, en };

export function messagesFor(locale: Locale): Messages {
  return messages[locale];
}
