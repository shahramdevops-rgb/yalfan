'use client';

import { languageNames, locales, directionOf } from '../i18n/locales';
import { messagesFor } from '../i18n/messages';
import { cormorant, vazirmatnArabic, vazirmatnLatin } from './fonts';
import './globals.css';

/**
 * What a visitor sees if the store's frame itself fails, which its layout guards against (an API
 * that cannot be reached only leaves the groups out of it, src/app/[locale]/layout.tsx). It replaces
 * the whole page, so it knows no language: it says it in all three, with a button to try again.
 * It draws its own <html>, so it names the store's faces on it, as the layout does.
 */
export default function GlobalError({ retry }: { error: unknown; retry: () => void }) {
  return (
    <html
      lang="fa"
      dir="rtl"
      className={`${vazirmatnArabic.variable} ${vazirmatnLatin.variable} ${cormorant.variable}`}
    >
      <body className="grid min-h-dvh content-center">
        <title>{messagesFor('fa').error.title}</title>
        <main className="wrap grid gap-10 py-16">
          {locales.map((locale) => {
            const words = messagesFor(locale).error;
            return (
              <section key={locale} lang={locale} dir={directionOf(locale)} className="grid justify-items-start gap-2">
                <h1 className="text-2xl leading-[1.3] font-light text-balance">{words.title}</h1>
                <p className="max-w-[34rem] text-ink-soft">{words.text}</p>
                <button
                  type="button"
                  onClick={retry}
                  aria-label={`${words.retry} (${languageNames[locale].full})`}
                  className="min-h-11 cursor-pointer underline decoration-gold underline-offset-[0.45em] hover:text-olive"
                >
                  {words.retry}
                </button>
              </section>
            );
          })}
        </main>
      </body>
    </html>
  );
}
