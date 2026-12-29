import type { Metadata } from 'next';
import { alternatesFor } from '../../../i18n/alternates';
import { currentLocale } from '../../../i18n/current';
import { messagesFor } from '../../../i18n/messages';
import { privacyPath } from '../../../shell/links';
import { TextPage } from '../../../shell/TextPage';

export async function generateMetadata(): Promise<Metadata> {
  const locale = await currentLocale();
  const { title, description } = messagesFor(locale).privacy;
  return { title, description, alternates: alternatesFor(locale, privacyPath) };
}

/**
 * The privacy page (task 11.7, ADR 0097): what the store and the workshop keep of a visitor and a buyer, and what they do
 * not. Each sentence is held to what is so: the cart's cookie, the login's and nothing else kept in the browser by tests
 * (screens/cart.spec.ts, screens/checkout.spec.ts, screens/terms.spec.ts), no other address asked by every test (screens/open.ts).
 */
export default async function PrivacyPage() {
  const { privacy: words } = messagesFor(await currentLocale());
  return (
    <TextPage
      id="privacy"
      title={words.title}
      lead={words.lead}
      parts={[
        { name: words.visit, text: words.visitText },
        { name: words.logIn, text: words.logInText },
        { name: words.order, text: words.orderText },
        { name: words.elsewhere, text: words.elsewhereText },
        { name: words.yours, text: words.yoursText },
      ]}
    />
  );
}
