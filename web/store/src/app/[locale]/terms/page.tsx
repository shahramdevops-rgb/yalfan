import type { Metadata } from 'next';
import { catalogIn } from '../../../catalog/catalog';
import { alternatesFor } from '../../../i18n/alternates';
import { currentLocale } from '../../../i18n/current';
import { messagesFor } from '../../../i18n/messages';
import { postSentence } from '../../../order/post';
import { termsPath } from '../../../shell/links';
import { TextPage } from '../../../shell/TextPage';

export async function generateMetadata(): Promise<Metadata> {
  const locale = await currentLocale();
  const { title, description } = messagesFor(locale).terms;
  return { title, description, alternates: alternatesFor(locale, termsPath) };
}

/**
 * The terms of purchase (task 11.7, ADR 0097): who sells, how a bag is ordered, its price, and the workshop's own texts on
 * delivery and returns, read from the panel's so they never say something else here than under a bag (ADR 0095). One not
 * written has no part. With no catalog to read the page fails as a bag's does, rather than say nothing of returns.
 */
export default async function TermsPage() {
  const locale = await currentLocale();
  const { terms: words, notes: names } = messagesFor(locale);
  const { notes, post } = await catalogIn(locale);
  const postCost = post ? postSentence(post) : undefined;
  return (
    <TextPage
      id="terms"
      title={words.title}
      lead={words.lead}
      parts={[
        { name: words.seller, text: words.sellerText },
        { name: words.order, text: words.orderText },
        { name: words.price, text: words.priceText },
        { name: words.photos, text: words.photosText },
        ...(notes.delivery
          ? [{ name: names.delivery, text: notes.delivery, also: postCost }]
          : postCost
            ? [{ name: names.delivery, text: postCost }]
            : []),
        ...(notes.returns ? [{ name: names.returns, text: notes.returns }] : []),
        { name: words.problem, text: words.problemText },
      ]}
    />
  );
}
