import Link from 'next/link';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { codeIn } from '../i18n/numbers';
import { links } from '../shell/links';
import { textLink } from '../shell/linkStyles';

interface HowToOrderProps {
  locale: Locale;
  words: Messages['bag'];
  /** The words of the link to the contact page. */
  contact: string;
  /** The code of the bag chosen, as on its label: the model's number and the bag's own (ADR 0016). */
  code: string;
}

/**
 * Where the bag will be bought (Phase 12), as drawn: a quiet block that says so and how to order until
 * then, not a button that does nothing, which reads as broken. With the bag's code, not in the
 * drawing (the developer, 1405/09/29): the buyer orders on the telephone, and by the code the workshop
 * knows the model, its pattern and its size. It is read out when another pattern or size changes it.
 */
export function HowToOrder({ locale, words, contact, code }: HowToOrderProps) {
  return (
    <div className="grid justify-items-start gap-1 bg-tint px-5 py-[1.1rem]">
      <p className="font-semibold">{words.soon}</p>
      <p className="text-sm text-pretty text-ink-soft">{words.soonText}</p>
      <p role="status" className="mt-1">
        <span className="text-sm text-ink-soft">{words.code}:</span>{' '}
        {/* Left to right whatever the page: Arabic digits around a hyphen would otherwise change places,
            and the code would not be the one on the label. */}
        <bdo dir="ltr" translate="no" className="text-lg font-medium">
          {codeIn(locale, code)}
        </bdo>
      </p>
      <Link href={links.contact(locale)} className={`${textLink} mt-1 py-1 text-sm`}>
        {contact}
      </Link>
    </div>
  );
}
