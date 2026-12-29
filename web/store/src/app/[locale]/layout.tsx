import type { Metadata, Viewport } from 'next';
import { connection } from 'next/server';
import { cache, type ReactNode } from 'react';
import { piecesIn, sellsIn } from '../../cart/cart';
import { readCart } from '../../cart/cookie';
import { cardsOf } from '../../catalog/cards';
import { catalogIn, type StoreCatalog } from '../../catalog/catalog';
import { storeOrigin } from '../../i18n/alternates';
import { frameLocale } from '../../i18n/current';
import { directionOf, type Locale } from '../../i18n/locales';
import { messagesFor } from '../../i18n/messages';
import { sharedAs } from '../../seo/share';
import { Footer } from '../../shell/Footer';
import { Header } from '../../shell/Header';
import browser from '../browser-colour.json';
import { faces } from '../fonts';
import '../globals.css';

// The store's one root layout, under its language (ADR 0061): every page of /fa, /ar and /en is drawn
// inside it, with its language and direction on <html>, so one stylesheet of logical properties lays
// Persian and Arabic out right to left and English left to right.

// A phone's browser paints its bar above the store in the page's cream. Written out in a file of its
// own, since a colour in the code fails web/checks/colours.test.ts; browser-colour.test.ts holds it to
// the theme's.
export const viewport: Viewport = { themeColor: browser.themeColor };

export async function generateMetadata(): Promise<Metadata> {
  const locale = await frameLocale();
  const messages = messagesFor(locale);
  const words = messages.meta;
  const catalog = await frameCatalog(locale);
  const newest = catalog && cardsOf(catalog).find((card) => card.photos.length > 0);
  return {
    // Each page's own address and its other languages are relative (src/i18n/alternates.ts); this is
    // what they are relative to.
    metadataBase: storeOrigin(),
    title: { default: words.title, template: `%s | ${words.brand}` },
    description: words.description,
    applicationName: words.brand,
    // A phone would otherwise turn any run of digits into a link to call.
    formatDetection: { telephone: false },
    // A page with no photo of its own to be shared with (the story, the contact page) is shared with the newest
    // bag's.
    openGraph: sharedAs(locale, messages, newest?.photos[0]),
  };
}

/**
 * The catalog for the frame: the groups in the header, the menu and the footer, and the photo a page is shared
 * with. When it cannot be read (the API is down and the store has no copy yet), the frame is drawn without them
 * rather than not at all: a page that needs the catalog then fails on its own, inside the frame, with the
 * store's error page ([locale]/error.tsx, which a failure in this layout would skip), and a page that does not
 * need it (the story, the contact page) still opens. Read once for each visit, so its failure is said once.
 */
const frameCatalog = cache(async (locale: Locale): Promise<StoreCatalog | null> => {
  // Outside the `try`: Next.js stops a page drawn at build by throwing from here, and a `catch` would
  // swallow that.
  await connection();
  try {
    return await catalogIn(locale);
  } catch (error) {
    console.error(`The ${locale} catalog could not be read; the frame is drawn without its groups.`, error);
    return null;
  }
});

export default async function StoreLayout({ children }: { children: ReactNode }) {
  const locale = await frameLocale();
  const words = messagesFor(locale);
  const groups = (await frameCatalog(locale))?.groups ?? [];
  const pieces = sellsIn(locale) ? piecesIn(await readCart()) : null;
  return (
    <html lang={locale} dir={directionOf(locale)} className={faces}>
      <body className="flex min-h-dvh flex-col">
        <a
          href="#main"
          className="sr-only focus:not-sr-only focus:fixed focus:start-4 focus:top-4 focus:z-50 focus:bg-canvas focus:px-4 focus:py-2"
        >
          {words.shell.skip}
        </a>
        <Header locale={locale} words={words.shell} groups={groups} pieces={pieces} />
        {/* Each page leaves its own room before the footer (`pb-page-end`). */}
        <main id="main" tabIndex={-1} className="flex-1 outline-none">
          {children}
        </main>
        <Footer locale={locale} words={words.shell} contact={words.contact} brand={words.meta.brand} groups={groups} />
      </body>
    </html>
  );
}
