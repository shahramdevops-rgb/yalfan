import { absoluteUrl, alternatesFor } from './alternates';
import { locales, type Locale } from './locales';

/** A page of the sitemap: its path after the language, and the languages it is offered in (`offeredAs`), or all three. */
export interface SitemapPage {
  path: string;
  written?: readonly Locale[];
}

/**
 * The sitemap's entries for some pages, each page once per language it is offered in, with the addresses of them all,
 * absolute, as a sitemap must have them.
 */
export function sitemapEntries(pages: readonly SitemapPage[]) {
  return pages.flatMap(({ path, written = locales }) =>
    written.map((locale) => {
      const { canonical, languages } = alternatesFor(locale, path, written);
      return {
        url: absoluteUrl(canonical),
        alternates: {
          languages: Object.fromEntries(Object.entries(languages).map(([lang, href]) => [lang, absoluteUrl(href)])),
        },
      };
    }),
  );
}
