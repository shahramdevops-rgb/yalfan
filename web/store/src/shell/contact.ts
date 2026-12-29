import type { Locale } from '../i18n/locales';
import { codeIn } from '../i18n/numbers';

// The workshop's own ways to be reached (task 11.3c, ADR 0077), the same in every language, so they are
// kept here once and not in each language's words. A number shown here is never one the panel logs in
// with (ADR 0026, ADR 0077): a login number in public invites a call asking for the code it was sent.

/** A line in Iran, in the groups its number is read in, without the 0 it is dialled with there. */
type Line = readonly [string, string, string];

const country = '98';
/** The workshop's number, a mobile one, which its messengers are on as well. */
const mobile: Line = ['912', '425', '0954'];
/** Its landline in Hamedan (task 11.7), which eNamad asks a shop for beside the mobile (ADR 0097). */
const landline: Line = ['81', '3442', '2401'];

/** The workshop's page on Instagram (the developer, 1405/10/03: «فعلا»). */
export const instagram = 'yalfan_bag';

/** Where the workshop is written to, and what its parcels and eNamad know its address by (task 11.7). */
export const email = 'shazghandir@gmail.com';
export const emailHref = `mailto:${email}`;
export const postalCode = '6518854859';

/** A line as it is dialled from anywhere, with no spaces. */
const dialled = (line: Line) => `+${country}${line.join('')}`;

/** The number as it is dialled from anywhere, for a search engine. */
export const phoneNumber = dialled(mobile);

/** Each number for a `tel:` link, which a phone dials as it is. */
export const phoneHref = `tel:${phoneNumber}`;
export const landlineHref = `tel:${dialled(landline)}`;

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
 * A line as each language's visitor reads it, in its own digits: at home in Iran «۰۹۱۲ ۴۲۵ ۰۹۵۴», the
 * way it is dialled there; from abroad, in Arabic and English, with the country's code.
 */
function lineIn(locale: Locale, line: Line): string {
  const grouped = line.join(' ');
  return codeIn(locale, locale === 'fa' ? `0${grouped}` : `+${country} ${grouped}`);
}

export const phoneIn = (locale: Locale) => lineIn(locale, mobile);
export const landlineIn = (locale: Locale) => lineIn(locale, landline);

export const instagramHref = `https://www.instagram.com/${instagram}/`;
