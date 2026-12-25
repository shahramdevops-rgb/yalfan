import Link from 'next/link';
import type { ReactNode } from 'react';
import type { StoreTag } from '../catalog/catalog';
import { LocalText } from '../catalog/LocalText';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { instagramHref } from './contact';
import { LanguageSwitch } from './LanguageSwitch';
import { addressOf, links } from './links';
import { Wordmark } from './Wordmark';

interface FooterProps {
  locale: Locale;
  words: Messages['shell'];
  brand: string;
  groups: StoreTag[];
}

/**
 * The footer, in the store's colour (variant B): the wordmark and a line about the workshop, the
 * shop's groups, the workshop's own pages, and the languages again at the foot, where a phone's
 * visitor who scrolled past the header finds them; Instagram among the workshop's pages since its address
 * came (task 11.3c). Left out until it has its content: the trust seal (after the store is public, O.13);
 * a box saying where a seal will go would read as unfinished to a buyer.
 */
export function Footer({ locale, words, brand, groups }: FooterProps) {
  return (
    <footer className="on-accent">
      <div className="wrap">
        <div className="grid gap-9 pt-[clamp(2.5rem,5vw,4.5rem)] pb-6 wide:grid-cols-[1.6fr_1fr_1fr]">
          {/* content-start: the column is as tall as the longest beside it, and its rows stay at the top. */}
          <div className="grid content-start justify-items-start gap-4">
            <Wordmark locale={locale} sub={words.sub} label={words.home} />
            <p className="max-w-[22rem] text-sm text-muted">{words.brandLine}</p>
          </div>
          <FooterColumn id="footer-shop" title={words.shop}>
            {groups.map((group) => (
              <FooterLink key={group.number} href={links.bags(locale, { group: addressOf(group) })}>
                <LocalText value={group.name} locale={locale} />
              </FooterLink>
            ))}
            <FooterLink href={links.bags(locale)}>{words.all}</FooterLink>
          </FooterColumn>
          <FooterColumn id="footer-brand" title={brand}>
            <FooterLink href={links.story(locale)}>{words.story}</FooterLink>
            <FooterLink href={links.contact(locale)}>{words.contact}</FooterLink>
            <FooterLink href={instagramHref}>{words.instagram}</FooterLink>
          </FooterColumn>
        </div>
        <div className="flex flex-wrap items-center justify-between gap-x-4 border-t border-hair pt-3 pb-6 text-xs text-muted">
          <p>{words.copyright}</p>
          <LanguageSwitch locale={locale} label={words.language} />
        </div>
      </div>
    </footer>
  );
}

function FooterColumn({ id, title, children }: { id: string; title: string; children: ReactNode }) {
  return (
    <nav aria-labelledby={id}>
      <h2 id={id} className="mb-[0.7rem] text-caption font-semibold">
        {title}
      </h2>
      <ul className="grid">{children}</ul>
    </nav>
  );
}

function FooterLink({ href, children }: { href: string; children: ReactNode }) {
  return (
    <li>
      <Link
        href={href}
        className="inline-block py-1 text-sm text-ink-soft transition-colors duration-300 ease-store hover:text-olive"
      >
        {children}
      </Link>
    </li>
  );
}
