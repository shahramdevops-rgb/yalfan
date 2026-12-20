'use client';

import { useParams } from 'next/navigation';
import { firstLocale, isLocale } from '../../i18n/locales';
import { messagesFor } from '../../i18n/messages';
import { textLink } from '../../shell/linkStyles';
import { Notice } from '../../shell/Notice';

/**
 * A page that failed, most often because the catalog could not be read (the API is down and the store
 * has no copy yet), inside the store's header and footer and in the visitor's language. «دوباره
 * امتحان کنید» asks the server for the page again. What failed is in the server's log, never on the
 * page: Next.js sends the browser only an identifier.
 */
export default function PageError({ retry }: { error: unknown; retry: () => void }) {
  const { locale } = useParams<{ locale: string }>();
  const words = messagesFor(isLocale(locale) ? locale : firstLocale).error;
  return (
    <Notice
      title={words.title}
      text={words.text}
      action={
        <button type="button" onClick={retry} className={`${textLink} min-h-11`}>
          {words.retry}
        </button>
      }
    />
  );
}
