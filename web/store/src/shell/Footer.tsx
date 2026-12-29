import Link from 'next/link';
import type { ReactNode } from 'react';
import type { StoreTag } from '../catalog/catalog';
import { LocalText } from '../catalog/LocalText';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { codeIn, fill } from '../i18n/numbers';
import { instagramHref, landlineHref, landlineIn, phoneHref, phoneIn, postalCode } from './contact';
import { LanguageSwitch } from './LanguageSwitch';
import { addressOf, links } from './links';
import { Telephone } from './Telephone';
import { Wordmark } from './Wordmark';

interface FooterProps {
  locale: Locale;
  words: Messages['shell'];
  contact: Messages['contact'];
  brand: string;
  groups: StoreTag[];
}

/**
 * The footer, in the store's colour (variant B): the wordmark and a line about the workshop with its address and
 * the ways to reach it, the shop's groups, the workshop's own pages, and at the foot the terms, the privacy page and
 * the languages again, where a phone's visitor who scrolled past the header finds them; Instagram among the workshop's
 * pages since its address came (task 11.3c). The address, the numbers and the two pages on every page since task 11.7,
 * as eNamad is said to ask; not the email, whose Latin letters are 34 KB more for a Persian page (ADR 0097 point 7).
 * Left out until it has its content: the trust seal (after the store is public, O.13); a box saying where a seal will
 * go would read as unfinished to a buyer.
 */
export function Footer({ locale, words, contact, brand, groups }: FooterProps) {
  return (
    <footer className="on-accent">
      <div className="wrap">
        <div className="grid gap-9 pt-[clamp(2.5rem,5vw,4.5rem)] pb-6 wide:grid-cols-[1.6fr_1fr_1fr]">
          {/* content-start: the column is as tall as the longest beside it, and its rows stay at the top. */}
          <div className="grid content-start justify-items-start gap-4">
            <Wordmark locale={locale} sub={words.sub} label={words.home} />
            <p className="max-w-[22rem] text-sm text-muted">{words.brandLine}</p>
            <address className="grid max-w-[22rem] justify-items-start gap-1 text-sm text-ink-soft not-italic">
              <p className="text-pretty">{contact.addressText}</p>
              <p>{fill(contact.postalCode, { code: codeIn(locale, postalCode) })}</p>
              <p className="flex flex-wrap gap-x-5">
                <Telephone href={phoneHref} number={phoneIn(locale)} className={footerLink} />
                <Telephone href={landlineHref} number={landlineIn(locale)} className={footerLink} />
              </p>
            </address>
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
        <div className="flex flex-wrap items-center gap-x-5 border-t border-hair pt-3 pb-6 text-xs text-muted">
          <p>{words.copyright}</p>
          <ul className="me-auto flex flex-wrap items-center gap-x-5">
            <FooterLink href={links.terms(locale)}>{words.terms}</FooterLink>
            <FooterLink href={links.privacy(locale)}>{words.privacy}</FooterLink>
          </ul>
          <LanguageSwitch locale={locale} label={words.language} />
        </div>
      </div>
    </footer>
  );
}

const footerLink = 'inline-block py-1 transition-colors duration-300 ease-store hover:text-olive';

function FooterColumn({ id, title, children }: { id: string; title: string; children: ReactNode }) {
  return (
    <nav aria-labelledby={id}>
      <h2 id={id} className="mb-[0.7rem] text-caption font-semibold">
        {title}
      </h2>
      <ul className="grid text-sm text-ink-soft">{children}</ul>
    </nav>
  );
}

function FooterLink({ href, children }: { href: string; children: ReactNode }) {
  return (
    <li>
      <Link href={href} className={footerLink}>
        {children}
      </Link>
    </li>
  );
}
