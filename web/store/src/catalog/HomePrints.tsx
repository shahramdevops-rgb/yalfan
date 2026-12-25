import Link from 'next/link';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { links } from '../shell/links';
import { SectionHead } from '../shell/SectionHead';
import { BagPhoto } from './BagPhoto';
import { relOf } from './choice';
import type { PrintCloth } from './home';
import { LocalText } from './LocalText';
import { clothFrame, sizesIn } from './photos';

interface HomePrintsProps {
  prints: readonly PrintCloth[];
  locale: Locale;
  words: Messages;
}

/** The columns by how many prints there are: written out for the build. Six fill a row, or two of three. */
const grids: Record<number, string> = {
  2: 'grid-cols-2 wide:grid-cols-4',
  4: 'grid-cols-2 wide:grid-cols-4',
  5: 'grid-cols-3 wide:grid-cols-5',
  6: 'grid-cols-3 wide:grid-cols-6',
};

/**
 * What is drawn on the cloths (ADR 0085), each a square of the cloth itself that opens its bags (task 11.4h),
 * as drawn. The cloth is a bag's own photo, brought close enough that the print fills the square, until the
 * workshop has photos of the cloths. One print alone is no choice and is not shown.
 */
export function HomePrints({ prints, locale, words }: HomePrintsProps) {
  if (prints.length < 2) {
    return null;
  }
  return (
    <section aria-labelledby="prints" className="wrap pt-page-end">
      <SectionHead id="prints">{words.home.prints}</SectionHead>
      <ul className={`grid gap-x-4 gap-y-6 ${grids[prints.length] ?? 'grid-cols-3 wide:grid-cols-4'}`}>
        {prints.map(({ print, photo }) => {
          const list = { prints: [print.id] };
          return (
            <li key={print.id}>
              <Link
                href={links.bags(locale, list)}
                rel={relOf(list)}
                prefetch={false}
                className="group grid gap-2 rounded-card text-center outline-offset-4"
              >
                <div className="relative aspect-square overflow-hidden rounded-card border border-hair bg-tint transition-[translate,border-color] duration-300 ease-store group-hover:-translate-y-[3px] group-hover:border-gold">
                  {/* Its name is under it, in the same link. */}
                  <BagPhoto
                    photo={photo}
                    sizes={sizesIn(clothFrame, photo)}
                    alt=""
                    className="absolute inset-0 size-full cloth object-cover"
                  />
                </div>
                <span className="min-w-0 text-sm font-medium break-words transition-colors duration-200 group-hover:text-olive">
                  <LocalText value={print.name} locale={locale} />
                </span>
              </Link>
            </li>
          );
        })}
      </ul>
    </section>
  );
}
