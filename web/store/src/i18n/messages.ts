import { ar } from './ar';
import { en } from './en';
import { fa } from './fa';
import type { Locale } from './locales';
import type { CountForms } from './numbers';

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
    /** The first page as the first step of a page's way back (the list's). */
    homePage: string;
    skip: string;
    nav: string;
    all: string;
    story: string;
    contact: string;
    menu: string;
    close: string;
    language: string;
    /** The search: its button in the header and the sheet it opens on a phone. */
    search: string;
    /** In the empty search field: what a bag can be looked for by. */
    searchHint: string;
    shop: string;
    brandLine: string;
    copyright: string;
  };
  home: {
    headline: string;
    lead: string;
    /** Over the first page's bags when there are more than it shows; `shell.all` when it shows them all. */
    latest: string;
    /** Beside that heading. */
    seeAll: string;
    /** After the last card, where a visitor who has seen them all goes on. */
    seeAllBags: string;
    /** The way to the list when the first page shows every bag: there they can be filtered. */
    filter: string;
  };
  /** The list of bags. `{group}`, `{title}`, `{search}`, `{page}` and `{pages}` are filled in. */
  list: {
    groups: string;
    colour: string;
    none: string;
    clear: string;
    /** Under the title, before the words searched for, and the link that takes them off. */
    searched: string;
    clearSearch: string;
    /** A search found no bag; after it, `home.seeAllBags`. */
    noneFound: string;
    /** The browser tab's title of a search. */
    searchTitle: string;
    /** No bag is in the store at all. */
    nothingYet: string;
    pages: string;
    previous: string;
    next: string;
    page: string;
    /** The browser tab's title of the second page and on. */
    pageTitle: string;
    description: string;
    groupDescription: string;
  };
  /** A bag's page. `{name}` is the model's, filled in. */
  bag: {
    /** The way back, for a screen reader: every bag, then the bag's group. */
    path: string;
    /** Over the choice of a fabric and colour, and of a size. */
    pattern: string;
    size: string;
    /** Where the bag will be bought (Phase 12), and how to order it until then. */
    soon: string;
    soonText: string;
    /** Before the code on the bag's label, which a buyer says on the telephone. */
    code: string;
    more: string;
    /** The browser tab's title of the model itself, with no pattern chosen. */
    title: string;
    /** For a search engine, while the workshop has written none in the page's language. */
    description: string;
  };
  /** The workshop's three steps, in their order. */
  workshop: {
    title: string;
    cutting: string;
    cuttingText: string;
    sewing: string;
    sewingText: string;
    checking: string;
    checkingText: string;
  };
  /**
   * Never shown: words a visitor may type that are true of every bag, which a search therefore never
   * fails on («کیف سبز» finds a green backpack; src/catalog/search.ts). Each in every form it is typed
   * in, since only the whole word counts, with «،» between them in every language.
   */
  search: { everyBag: string };
  counts: { bags: CountForms };
  notFound: { title: string; text: string; back: string };
  error: { title: string; text: string; retry: string };
}

const messages: Record<Locale, Messages> = { fa, ar, en };

export function messagesFor(locale: Locale): Messages {
  return messages[locale];
}
