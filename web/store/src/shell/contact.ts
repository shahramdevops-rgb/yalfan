import type { Locale } from '../i18n/locales';
import { codeIn } from '../i18n/numbers';

// The workshop's own ways to be reached (task 11.3c, ADR 0077), the same in every language, so they are
// kept here once and not in each language's words. A number shown here is never one the panel logs in
// with (ADR 0026, ADR 0077): a login number in public invites a call asking for the code it was sent.

/** The workshop's number, as a telephone dials it from anywhere. */
const phone = { country: '98', national: '9124250954' };

/** The workshop's page on Instagram (the developer, 1405/10/03: «فعلا»). */
export const instagram = 'yalfan_bag';

/** The number as it is dialled from anywhere, with no spaces, for a search engine. */
export const phoneNumber = `+${phone.country}${phone.national}`;

/** The number for a `tel:` link, which a phone dials as it is. */
export const phoneHref = `tel:${phoneNumber}`;

/**
 * A chat with the same number on Telegram, Telegram's own form of a link to a number. It opens only while
 * that account lets anyone find it by its number (Telegram's privacy settings; ADR 0077 point 4).
 */
export const telegramHref = `https://t.me/${phoneNumber}`;

/**
 * Whether a language's page offers Telegram: it is for the visitors from abroad (the developer, 1405/10/03);
 * the Persian page names the messengers its own readers have.
 */
export function offersTelegram(locale: Locale): boolean {
  return locale !== 'fa';
}

/**
 * The number as each language's visitor reads it, in its own digits: at home in Iran «۰۹۱۲ ۴۲۵ ۰۹۵۴», the
 * way it is dialled there; from abroad, in Arabic and English, with the country's code.
 */
export function phoneIn(locale: Locale): string {
  const [operator, rest] = [phone.national.slice(0, 3), phone.national.slice(3)];
  const grouped = `${operator} ${rest.slice(0, 3)} ${rest.slice(3)}`;
  return codeIn(locale, locale === 'fa' ? `0${grouped}` : `+${phone.country} ${grouped}`);
}

export const instagramHref = `https://www.instagram.com/${instagram}/`;
