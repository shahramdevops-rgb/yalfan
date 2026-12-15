import Link from 'next/link';
import type { ReactNode } from 'react';
import type { StoreOption } from '../catalog/catalog';
import { LocalText } from '../catalog/LocalText';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { LanguageSwitch } from './LanguageSwitch';
import { links } from './links';
import { MenuSheet } from './MenuSheet';
import { Wordmark } from './Wordmark';

interface HeaderProps {
  locale: Locale;
  words: Messages['shell'];
  /** The bags' groups the store shows, in the order the workshop added them (ADR 0060 point 9). */
  groups: StoreOption[];
}

/**
 * The header, as drawn (variant B): a line in the store's colour above it; then, staying in view, the
 * wordmark at the start, the groups and the story beside it, the languages at the end. On a phone
 * the groups and the languages are in the menu. Search comes with the list it searches (11.3).
 */
export function Header({ locale, words, groups }: HeaderProps) {
  const wordmark = <Wordmark locale={locale} sub={words.sub} label={words.home} />;
  return (
    <>
      <p className="bg-accent-deep px-(--pad) py-[0.45rem] text-center text-xs text-on-accent">{words.made}</p>
      <header className="sticky top-0 z-20 border-b border-hair bg-canvas/90 backdrop-blur-md">
        <div className="wrap flex min-h-(--header-height) items-center gap-4">
          <MenuSheet label={words.menu} closeLabel={words.close} head={wordmark}>
            <nav aria-label={words.nav} className="grid">
              {groups.map((group) => (
                <MenuLink key={group.id} href={links.bags(locale, group.id)}>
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
              <NavLink key={group.id} href={links.bags(locale, group.id)}>
                <LocalText value={group.name} locale={locale} />
              </NavLink>
            ))}
            <NavLink href={links.story(locale)}>{words.story}</NavLink>
          </nav>
          <div className="ms-auto hidden wide:block">
            <LanguageSwitch locale={locale} label={words.language} />
          </div>
        </div>
      </header>
    </>
  );
}

/** A link in the header's row: its words, and a line under them that grows from the middle. */
function NavLink({ href, children }: { href: string; children: ReactNode }) {
  return (
    <Link
      href={href}
      className="relative py-[0.4rem] whitespace-nowrap text-ink-soft transition-colors duration-300 ease-store after:absolute after:inset-x-0 after:bottom-[0.1rem] after:h-px after:scale-x-0 after:bg-accent after:transition-transform after:duration-500 after:ease-store after:content-[''] hover:text-ink hover:after:scale-x-100"
    >
      {children}
    </Link>
  );
}

/** A row of the phone's menu, in the display face, with a hairline under it. */
function MenuLink({ href, children }: { href: string; children: ReactNode }) {
  return (
    <Link
      href={href}
      className="flex items-center border-b border-hair py-[0.95rem] display text-lg transition-colors duration-300 ease-store hover:text-olive"
    >
      {children}
    </Link>
  );
}
