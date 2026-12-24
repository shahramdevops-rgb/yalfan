'use client';

import { usePathname, useSearchParams } from 'next/navigation';
import { relOf } from '../catalog/choice';
import { languageNames, locales, pathIn, type Locale } from '../i18n/locales';
import { searchKey } from './links';

interface LanguageSwitchProps {
  locale: Locale;
  /** The group's name, in the page's language. */
  label: string;
}

/**
 * The same page in each of the store's languages, as links, so a search engine and a visitor with no
 * script follow them too; the query is kept, so a filtered list stays filtered. Each language is
 * named in its own script and marked with its language, so a screen reader says «العربية» in Arabic
 * on a Persian page. A full load, not the router's: the page's language and direction are on <html>.
 * On a list searched, narrowed by print or colour or ordered by price, a search engine is told not to
 * follow them (`relOf`).
 *
 * Every page of the store is drawn for each visit (src/catalog/catalog.ts), so the address is read on
 * the server; a page drawn once at build would need a <Suspense> around this, and the build says so.
 */
export function LanguageSwitch({ locale, label }: LanguageSwitchProps) {
  const pathname = usePathname();
  const query = useSearchParams();
  const rel = relOf({
    search: query.get(searchKey) ?? '',
    prints: query.getAll('print'),
    colours: query.getAll('colour'),
    sort: query.get('sort') ?? undefined,
  });
  return (
    <div role="group" aria-label={label} translate="no" className="flex items-center text-xs">
      {locales.map((each) => (
        <a
          key={each}
          href={pathIn(each, pathname, query.toString())}
          rel={rel}
          lang={each}
          hrefLang={each}
          aria-label={languageNames[each].full}
          aria-current={each === locale ? 'true' : undefined}
          className="inline-grid min-h-11 min-w-9 place-items-center px-[0.4rem] text-muted decoration-gold underline-offset-[0.4em] transition-colors duration-300 ease-store hover:text-ink aria-[current]:text-ink aria-[current]:underline"
        >
          {languageNames[each].short}
        </a>
      ))}
    </div>
  );
}
