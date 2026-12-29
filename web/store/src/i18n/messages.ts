import { ar } from './ar';
import { en } from './en';
import type { ErrorWords } from './errors';
import { fa } from './fa';
import type { ColourCode } from '../catalog/catalog';
import type { Locale } from './locales';
import type { CountForms } from './numbers';

/**
 * Every word the store's pages show, one file per language (CLAUDE.md: no text in a component). The
 * words are the drawing's (docs/design/store.md), placeholders until the workshop writes its own
 * (1405/09/24: «همه رو خودمون مینوسیم»); the Arabic was written without a native reader and is
 * read by one before the store goes public (11.7c). Each file must fill every field, so a word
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
    /** The workshop's page on Instagram, in the footer and on the contact page (task 11.3c). */
    instagram: string;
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
    /** The terms and the privacy page, beside the copyright on every page's footer (task 11.7). */
    terms: string;
    privacy: string;
  };
  home: {
    /** Its words that belong together are joined by `\u00a0`, so a line never ends between them. */
    headline: string;
    lead: string;
    /** The second way on at the top, beside `seeAllBags`: to the story. */
    meet: string;
    /** The workshop's own photo at the top, for one who cannot see it: whatever it shows of the bags. */
    topPhoto: string;
    /** On the label sewn on the top photo, over the name of the bag it shows. */
    newestBag: string;
    /** On that label over the brand's name, when the photo is the workshop's own. */
    labelKind: string;
    /** Over the groups. */
    groups: string;
    /** Over the first page's bags when there are more than it shows; `shell.all` when it shows them all. */
    latest: string;
    /** Beside that heading. */
    seeAll: string;
    /** The first page's main way on, and the way back to every bag from a list or a page with none. */
    seeAllBags: string;
    /** The way to the list when the first page shows every bag: there they can be filtered. */
    filter: string;
    /** Over the prints, each opening the bags of it (ADR 0085). */
    prints: string;
  };
  /** The list of bags. `{group}`, `{title}`, `{print}`, `{colour}`, `{search}`, `{page}` and `{pages}` are filled in. */
  list: {
    groups: string;
    /** What is drawn on the cloth, «گلیم» (ADR 0085), not the bag's own «طرح» of its page (`bag.pattern`). */
    print: string;
    colour: string;
    /** The order of the list (task 11.5), and its three: the newest first, or by price. */
    order: string;
    newest: string;
    cheap: string;
    dear: string;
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
    /** Of a list of one group, `{group}` being its name. */
    groupDescription: string;
    /** Of the list of one print or one colour, `{title}` being its title: no word of Persian patterns, which a leopard print is not. */
    subjectDescription: string;
    /** The title of the list of one print, «کیف پلنگی», and of one colour, «کیف زرد» (ADR 0088). */
    printTitle: string;
    colourTitle: string;
  };
  /**
   * A bag's price (ADR 0079): the amount, `{n}` in the page's digits, on Persian pages alone for now; and
   * in place of one the workshop has not typed, or does not show in that language.
   */
  price: { amount: string; ask: string };
  /**
   * How large a bag is (ADR 0081): each measure by its name, `{n}` centimetres, joined by `join.between`, and
   * the unit once after them all. A no-break space before the unit.
   */
  measures: { heading: string; width: string; height: string; depth: string; strap: string; unit: string };
  /** Over each of the workshop's texts folded under a bag; the texts themselves are written in the panel (ADR 0095). */
  notes: { care: string; delivery: string; returns: string };
  /**
   * The thirteen colours a bag is found by (ADR 0069), as the filter, a page's title and a photo's words
   * say them; never under a circle, which shows the colour itself. In the case they take inside a sentence.
   */
  colours: Record<ColourCode, string>;
  /**
   * How a list of colours is joined, «مشکی، سفید و قرمز», the same in every browser and on the server,
   * where `Intl.ListFormat` differs by the data each has (Persian's, a comma before «و», is not the
   * workshop's).
   */
  join: { between: string; last: string };
  /** A bag's page. `{name}` is the model's, filled in. */
  bag: {
    /** The way back, for a screen reader: every bag, then the bag's group. */
    path: string;
    /** Over the choice of one of the model's bags (task 11.4i), and of a size. */
    pattern: string;
    /** A bag of the model with no fabric said and no colour guessed: by its number in the model. */
    patternNumber: string;
    size: string;
    /** The bag's photos, for a screen reader: the group of their small photos. */
    photos: string;
    /** A small photo, which shows that photo large: «عکس ۲ از ۳». */
    photoOf: string;
    /** A photo of a bag of several, for one who cannot see it: its name and which photo it is. */
    photoAlt: string;
    /**
     * The zoom (task 11.4c): the button that takes the photo closer and back, and the large photo that opens
     * it; on a bag of several photos the large photo says which it is, «بزرگ‌نمایی عکس ۲ از ۳».
     */
    zoom: string;
    zoomOf: string;
    /** In the zoom, the way to the photo before and the next. */
    previous: string;
    next: string;
    /** How to order a bag that is not put in a cart: in Arabic and English, and one with no price (task 11.7b). */
    order: string;
    orderText: string;
    /** The same of one the workshop has said is sold out, and the short word for it on a card and a square. */
    soldOut: string;
    soldOutText: string;
    soldOutShort: string;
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
   * The story's page (task 11.3c): its title, the first paragraph in the larger face, how a bag
   * is made and how one is ordered. The
   * assistant's draft from what is known to be true, until the workshop writes its own.
   */
  story: { title: string; description: string; lead: string; making: string; ordering: string };
  /**
   * The contact page (task 11.3c, ADR 0077): what each line of it says. The number and the Instagram
   * page are the same in every language (src/shell/contact.ts); the address is written in each.
   */
  contact: {
    title: string;
    description: string;
    lead: string;
    phone: string;
    messengers: string;
    landline: string;
    email: string;
    /** Telegram's name and its link's words, on the pages that offer it (src/shell/contact.ts). */
    telegram: string;
    telegramLink: string;
    hours: string;
    address: string;
    addressText: string;
    /** `{code}` is the postal code, filled in in the page's digits. */
    postalCode: string;
    wholesale: string;
    wholesaleText: string;
  };
  /**
   * The terms of purchase (task 11.7, ADR 0097): each part's name and what it says. Between `photosText` and
   * `problem` stand the workshop's own texts on delivery and returns, from the panel (`notes`), so the two never
   * say different things.
   */
  terms: {
    title: string;
    description: string;
    lead: string;
    seller: string;
    sellerText: string;
    order: string;
    orderText: string;
    price: string;
    priceText: string;
    photos: string;
    photosText: string;
    problem: string;
    problemText: string;
  };
  /**
   * The privacy page (task 11.7, ADR 0097). Every sentence is what the store and the workshop really do: a change that
   * asks a visitor for something, counts visits or loads another company's script changes this page with it.
   */
  privacy: {
    title: string;
    description: string;
    lead: string;
    visit: string;
    visitText: string;
    /** The login's cookie, his number and the SMS sent to it (ADR 0099). */
    logIn: string;
    logInText: string;
    order: string;
    orderText: string;
    elsewhere: string;
    elsewhereText: string;
    yours: string;
    yoursText: string;
  };
  /**
   * Never shown: words a visitor may type that are true of every bag, which a search therefore never
   * fails on («کیف سبز» finds a green backpack; src/catalog/search.ts). Each in every form it is typed
   * in, since only the whole word counts, with «،» between them in every language.
   */
  search: { everyBag: string };
  /**
   * Other words for a colour than `colours` has, found by the search («خاکستری» for «طوسی»), with «،»
   * between several. Each language has its own, so they are not the same keys in every file.
   */
  alsoColours: Partial<Record<ColourCode, string>>;
  counts: { bags: CountForms };
  notFound: { title: string; text: string; back: string };
  /** Written in errors.ts, which the browser gets with every page. */
  error: ErrorWords;
  /** In place of a page, to an address that asked for too many at once (src/proxy.ts, ADR 0097). */
  busy: { title: string; text: string };
}

const messages: Record<Locale, Messages> = { fa, ar, en };

export function messagesFor(locale: Locale): Messages {
  return messages[locale];
}
