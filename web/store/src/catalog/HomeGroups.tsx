import Link from 'next/link';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { countIn } from '../i18n/numbers';
import { addressOf, links } from '../shell/links';
import { SectionHead } from '../shell/SectionHead';
import { BagPhoto } from './BagPhoto';
import type { BagCard } from './cards';
import type { StoreCatalog, StoreGroup } from './catalog';
import { pairFor } from './home';
import { LocalText } from './LocalText';
import { NoPhoto } from './NoPhoto';
import { groupFrame, sizesIn } from './photos';

interface HomeGroupsProps {
  catalog: StoreCatalog;
  cards: readonly BagCard[];
  /** The bag at the top of the page, not shown again here where others can be (home.ts). */
  top: BagCard | null;
  locale: Locale;
  words: Messages;
}

/** The columns by how many groups there are, so none stands alone in a row: written out for the build. */
const grids: Record<number, string> = {
  2: 'wide:grid-cols-2',
  3: 'wide:grid-cols-3',
  4: 'grid-cols-2 wide:grid-cols-4',
};

/**
 * The groups, each a wide photo to open its bags (task 11.4h), as drawn: the workshop's own photo of the group
 * (ADR 0087), or else its two newest bags side by side. One under another on a phone, as drawn, while they are
 * three at most. One group alone is every bag, so it is no choice and is not shown.
 */
export function HomeGroups({ catalog, cards, top, locale, words }: HomeGroupsProps) {
  const { groups } = catalog;
  if (groups.length < 2) {
    return null;
  }
  const across = groups.length > 4 ? 3 : groups.length;
  return (
    <section aria-labelledby="groups" className="wrap pt-page-end">
      <SectionHead id="groups">{words.home.groups}</SectionHead>
      <ul
        className={`grid gap-[clamp(1.25rem,2.5vw,1.75rem)] ${grids[groups.length] ?? 'grid-cols-2 wide:grid-cols-3'}`}
      >
        {groups.map((group) => (
          <li key={group.number}>
            <Link
              href={links.bags(locale, { group: addressOf(group) })}
              className="group block rounded-card outline-offset-4"
            >
              <div className="relative aspect-[4/3] overflow-hidden rounded-card bg-tint">
                <GroupPhoto group={group} pair={pairFor(cards, group, top)} across={across} />
              </div>
              {/* Its count said after its name, in the one link. */}
              <div className="mt-3 flex flex-wrap items-baseline justify-between gap-x-3">
                <h3 className="min-w-0 text-[1.0625rem] leading-[1.5] font-semibold break-words transition-colors duration-200 group-hover:text-olive">
                  <LocalText value={group.name} locale={locale} />
                </h3>
                <span className="text-caption text-muted">
                  {countIn(
                    locale,
                    words.counts.bags,
                    cards.filter((card) => card.group?.number === group.number).length,
                  )}
                </span>
              </div>
            </Link>
          </li>
        ))}
      </ul>
    </section>
  );
}

/** Closer under the pointer or the keyboard's focus, as every photo that opens something. */
const closer = 'transition-transform duration-600 ease-store group-hover:scale-[1.04] group-focus-visible:scale-[1.04]';

function GroupPhoto({ group, pair, across }: { group: StoreGroup; pair: ReturnType<typeof pairFor>; across: number }) {
  const shown = group.photo ? [group.photo] : pair;
  if (shown.length === 0) {
    return <NoPhoto />;
  }
  const frame = groupFrame(across, shown.length > 1);
  return (
    // A seam of the page's cream between the two, each cut by its own half.
    <div className="absolute inset-0 flex gap-1 bg-canvas">
      {shown.map((photo) => (
        <div key={photo.id} className="relative flex-1 overflow-hidden bg-tint">
          {/* Its group's name is under it, in the same link. */}
          <BagPhoto
            photo={photo}
            sizes={sizesIn(frame, photo)}
            alt=""
            className={`absolute inset-0 size-full object-cover ${closer}`}
          />
        </div>
      ))}
    </div>
  );
}
