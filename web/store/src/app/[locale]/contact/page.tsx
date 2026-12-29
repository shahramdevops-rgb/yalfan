import type { Metadata } from 'next';
import type { ReactNode } from 'react';
import { alternatesFor } from '../../../i18n/alternates';
import { currentLocale } from '../../../i18n/current';
import { messagesFor } from '../../../i18n/messages';
import { codeIn, fill } from '../../../i18n/numbers';
import {
  email,
  emailHref,
  instagram,
  instagramHref,
  landlineHref,
  landlineIn,
  offersTelegram,
  phoneHref,
  phoneIn,
  postalCode,
  telegramHref,
} from '../../../shell/contact';
import { StructuredData } from '../../../seo/StructuredData';
import { workshopOf } from '../../../seo/structured';
import { contactPath } from '../../../shell/links';
import { textLink } from '../../../shell/linkStyles';
import { Telephone } from '../../../shell/Telephone';

export async function generateMetadata(): Promise<Metadata> {
  const locale = await currentLocale();
  const words = messagesFor(locale);
  return {
    title: words.contact.title,
    description: words.contact.description,
    alternates: alternatesFor(locale, contactPath),
  };
}

/**
 * The contact page (task 11.3c, ADR 0077), where a bag's page sends a buyer to order: its heading and how
 * to order beside the workshop's ways to be reached. The number stands in large type, a tap dialling it,
 * since the workshop sells on the telephone; the landline, Telegram for the visitors from abroad, the email,
 * Instagram and the address as rows under it, and the wholesale buyers' line in a box of its own. No map, which would load another company's script into
 * the store, and no form, which needs someone to answer it (docs/design/store.md, 11.0b).
 */
export default async function ContactPage() {
  const locale = await currentLocale();
  const messages = messagesFor(locale);
  const { contact: words, shell } = messages;
  return (
    <section
      aria-labelledby="contact"
      className="wrap grid items-start gap-x-[clamp(2rem,6vw,5rem)] gap-y-8 pt-[clamp(1.5rem,3.5vw,2.75rem)] pb-page-end wide:grid-cols-[1fr_1.1fr] wide:pt-[clamp(2.5rem,6vw,5.5rem)]"
    >
      <StructuredData data={workshopOf(locale, messages)} />
      <div className="grid content-start gap-4">
        <h1
          id="contact"
          className="display text-headline leading-[1.3] text-balance en:font-mark en:leading-[1.05] en:font-medium"
        >
          {words.title}
        </h1>
        <p className="max-w-[30rem] text-pretty text-ink-soft">{words.lead}</p>
      </div>
      <div className="grid gap-8">
        <dl className="grid">
          <Row term={words.phone}>
            <Telephone
              href={phoneHref}
              number={phoneIn(locale)}
              className="inline-block py-1 display text-[clamp(1.75rem,1rem+2.4vw,2.75rem)] leading-[1.3] font-semibold transition-colors duration-300 ease-store hover:text-olive"
            />
            <p className="text-sm text-pretty text-ink-soft">{words.messengers}</p>
            <p className="text-sm text-muted">{words.hours}</p>
          </Row>
          <Row term={words.landline}>
            <Telephone href={landlineHref} number={landlineIn(locale)} className={textLink} />
          </Row>
          {offersTelegram(locale) && (
            <Row term={words.telegram}>
              <a href={telegramHref} className={textLink}>
                {words.telegramLink}
              </a>
            </Row>
          )}
          <Row term={words.email}>
            <a href={emailHref} dir="ltr" translate="no" className={`${textLink} wrap-anywhere`}>
              {email}
            </a>
          </Row>
          <Row term={shell.instagram}>
            <a href={instagramHref} dir="ltr" translate="no" className={textLink}>
              @{instagram}
            </a>
          </Row>
          <Row term={words.address}>
            <p className="max-w-[30rem] text-pretty">{words.addressText}</p>
            <p className="text-sm text-muted">{fill(words.postalCode, { code: codeIn(locale, postalCode) })}</p>
          </Row>
        </dl>
        <div className="grid gap-1 rounded-card border border-hair-strong px-5 py-[1.1rem]">
          <h2 className="font-semibold">{words.wholesale}</h2>
          <p className="text-sm text-pretty text-muted">{words.wholesaleText}</p>
        </div>
      </div>
    </section>
  );
}

/** One of the ways to be reached: its name, quiet, beside what it is, on a hairline above both. */
function Row({ term, children }: { term: string; children: ReactNode }) {
  return (
    <div className="grid gap-x-6 gap-y-1 border-t border-hair-strong py-[1.1rem] wide:grid-cols-[7.5rem_1fr]">
      <dt className="pt-1 text-caption text-muted">{term}</dt>
      <dd className="grid justify-items-start gap-1">{children}</dd>
    </div>
  );
}
