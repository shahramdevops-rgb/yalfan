import Link from 'next/link';
import { frameLocale } from '../../i18n/current';
import { messagesFor } from '../../i18n/messages';
import { links } from '../../shell/links';
import { textLink } from '../../shell/linkStyles';
import { Notice } from '../../shell/Notice';

/**
 * A page of the store that does not exist, in the visitor's language (Persian for an address with
 * none of the store's) and inside the store's header and footer, so the visitor finds the way on
 * from it. Answered with 404, and marked for search engines not to keep (Next.js adds `noindex`).
 */
export default async function NotFound() {
  const locale = await frameLocale();
  const words = messagesFor(locale).notFound;
  return (
    <Notice
      title={words.title}
      text={words.text}
      action={
        <Link href={links.home(locale)} className={`${textLink} min-h-11`}>
          {words.back}
        </Link>
      }
    />
  );
}
