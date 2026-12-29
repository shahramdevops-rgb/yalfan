import { CartLink } from '../cart/CartLink';
import type { StoreTag } from '../catalog/catalog';
import { LocalText } from '../catalog/LocalText';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { LanguageSwitch } from './LanguageSwitch';
import { addressOf, links } from './links';
import { MenuSheet } from './MenuSheet';
import { MenuLink, NavLink } from './NavLink';
import { SearchField } from './SearchField';
import { SearchSheet } from './SearchSheet';
import { Wordmark } from './Wordmark';

interface HeaderProps {
  locale: Locale;
  words: Messages['shell'];
  /** The bags' groups the store shows, in the order the workshop added them (ADR 0060 point 9). */
  groups: StoreTag[];
  /** How many bags are in the visitor's cart, or nothing on the pages that have no cart (task 11.7b). */
  pieces: number | null;
}

/**
 * The header, as drawn (variant B): a line in the store's colour above it; then, staying in view, the
 * wordmark at the start, the groups and the story beside it, the search and the languages at the end.
 * On a phone the groups and the languages are in the menu, and the search is a sheet behind its sign. The cart's sign
 * is last at every width.
 */
export function Header({ locale, words, groups, pieces }: HeaderProps) {
  const wordmark = <Wordmark locale={locale} sub={words.sub} label={words.home} />;
  return (
    <>
      <p className="bg-accent-deep px-(--pad) py-[0.45rem] text-center text-xs text-on-accent">{words.made}</p>
      <header className="sticky top-0 z-20 border-b border-hair bg-canvas/90 backdrop-blur-md">
        <div className="wrap flex min-h-(--header-height) items-center gap-4">
          <MenuSheet label={words.menu} closeLabel={words.close} head={wordmark}>
            <nav aria-label={words.nav} className="grid">
              {groups.map((group) => (
                <MenuLink key={group.number} href={links.bags(locale, { group: addressOf(group) })}>
                  <LocalText value={group.name} locale={locale} />
                </MenuLink>
              ))}
              <MenuLink href={links.bags(locale)}>{words.all}</MenuLink>
              <MenuLink href={links.story(locale)}>{words.story}</MenuLink>
              <MenuLink href={links.contact(locale)}>{words.contact}</MenuLink>
            </nav>
            <LanguageSwitch locale={locale} label={words.language} />
          </MenuSheet>
          {wordmark}
          <nav
            aria-label={words.nav}
            className="ms-6 hidden min-w-0 flex-wrap gap-x-[clamp(1rem,2vw,2rem)] text-sm wide:flex"
          >
            {groups.map((group) => (
              <NavLink key={group.number} href={links.bags(locale, { group: addressOf(group) })}>
                <LocalText value={group.name} locale={locale} />
              </NavLink>
            ))}
            <NavLink href={links.story(locale)}>{words.story}</NavLink>
          </nav>
          <div className="ms-auto hidden flex-none items-center gap-3 wide:flex">
            <SearchField locale={locale} label={words.search} hint={words.searchHint} />
            <LanguageSwitch locale={locale} label={words.language} />
          </div>
          <SearchSheet locale={locale} label={words.search} hint={words.searchHint} closeLabel={words.close} />
          {pieces !== null && <CartLink locale={locale} pieces={pieces} />}
        </div>
      </header>
    </>
  );
}
