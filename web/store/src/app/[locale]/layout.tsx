import type { Metadata, Viewport } from 'next';
import { connection } from 'next/server';
import type { ReactNode } from 'react';
import { catalogIn, type StoreOption } from '../../catalog/catalog';
import { storeOrigin } from '../../i18n/alternates';
import { frameLocale } from '../../i18n/current';
import { directionOf, type Locale } from '../../i18n/locales';
import { messagesFor } from '../../i18n/messages';
import { Footer } from '../../shell/Footer';
import { Header } from '../../shell/Header';
import browser from '../browser-colour.json';
import { cormorant, vazirmatnArabic, vazirmatnLatin } from '../fonts';
import '../globals.css';

// The store's one root layout, under its language (ADR 0061): every page of /fa, /ar and /en is drawn
// inside it, with its language and direction on <html>, so one stylesheet of logical properties lays
// Persian and Arabic out right to left and English left to right.

// A phone's browser paints its bar above the store in the page's cream. Written out in a file of its
// own, since a colour in the code fails web/checks/colours.test.ts; browser-colour.test.ts holds it to
// the theme's.
export const viewport: Viewport = { themeColor: browser.themeColor };

export async function generateMetadata(): Promise<Metadata> {
  const words = messagesFor(await frameLocale()).meta;
  return {
    // Each page's own address and its other languages are relative (src/i18n/alternates.ts); this is
    // what they are relative to.
    metadataBase: storeOrigin(),
    title: { default: words.title, template: `%s | ${words.brand}` },
    description: words.description,
    applicationName: words.brand,
    // A phone would otherwise turn any run of digits into a link to call.
    formatDetection: { telephone: false },
  };
}

/**
 * The groups for the header, the menu and the footer. When the catalog cannot be read (the API is
 * down and the store has no copy yet), the frame is drawn without them rather than not at all: a page
 * that needs the catalog then fails on its own, inside the frame, with the store's error page
 * ([locale]/error.tsx, which a failure in this layout would skip), and a page that does not need it
 * (the story, the contact page) still opens.
 */
async function groupsIn(locale: Locale): Promise<StoreOption[]> {
  // Outside the `try`: Next.js stops a page drawn at build by throwing from here, and a `catch` would
  // swallow that.
  await connection();
  try {
    return (await catalogIn(locale)).groups;
  } catch (error) {
    console.error(`The ${locale} catalog could not be read; the frame is drawn without its groups.`, error);
    return [];
  }
}

export default async function StoreLayout({ children }: { children: ReactNode }) {
  const locale = await frameLocale();
  const words = messagesFor(locale);
  const groups = await groupsIn(locale);
  return (
    <html
      lang={locale}
      dir={directionOf(locale)}
      className={`${vazirmatnArabic.variable} ${vazirmatnLatin.variable} ${cormorant.variable}`}
    >
      <body className="flex min-h-dvh flex-col">
        <a
          href="#main"
          className="sr-only focus:not-sr-only focus:fixed focus:start-4 focus:top-4 focus:z-50 focus:bg-canvas focus:px-4 focus:py-2"
        >
          {words.shell.skip}
        </a>
        <Header locale={locale} words={words.shell} groups={groups} />
        {/* The page ends in cream before the footer, so a block in the store's colour at its end (the
            first page's band) never runs into the footer's. */}
        <main id="main" tabIndex={-1} className="flex-1 pb-[clamp(3.5rem,8vw,7rem)] outline-none">
          {children}
        </main>
        <Footer locale={locale} words={words.shell} brand={words.meta.brand} groups={groups} />
      </body>
    </html>
  );
}
