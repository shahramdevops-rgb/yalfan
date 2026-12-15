import { alternatesFor, storeOrigin } from './alternates';
import { locales } from './locales';

/**
 * The sitemap's entries for some pages, each page once per language with the addresses of all three,
 * absolute, as a sitemap must have them. `paths` are each page's path after the language.
 */
export function sitemapEntries(paths: readonly string[]) {
  const origin = storeOrigin();
  const absolute = (path: string) => new URL(path, origin).href;
  return paths.flatMap((path) =>
    locales.map((locale) => {
      const { canonical, languages } = alternatesFor(locale, path);
      return {
        url: absolute(canonical),
        alternates: {
          languages: Object.fromEntries(Object.entries(languages).map(([lang, href]) => [lang, absolute(href)])),
        },
      };
    }),
  );
}
