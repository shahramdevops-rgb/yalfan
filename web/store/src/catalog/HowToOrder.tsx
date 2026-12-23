import Link from 'next/link';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { codeIn } from '../i18n/numbers';
import { links } from '../shell/links';
import { mainLink } from '../shell/linkStyles';
import type { StoreText } from './catalog';
import { LocalText } from './LocalText';

interface HowToOrderProps {
  locale: Locale;
  words: Messages['bag'];
  /** The words of the link to the contact page. */
  contact: string;
  /** The code of the bag chosen: the model's number and the bag's in it, «۱۰۹-۲» (task 11.4i). */
  code: string;
  /** The size chosen, said beside the code, which names the bag in every size; none for a model without. */
  size: StoreText | null;
}

/**
 * Where the bag will be bought (Phase 12), as drawn in the second look (task 11.4f): a box edged with a
 * hairline that says so and how to order until then, with the way to the workshop as the page's one main
 * button, rather than a button to buy that does nothing, which reads as broken. With the bag's code, not
 * in the drawing (the developer, 1405/09/29): the buyer orders on the telephone, and by the code and the
 * size the workshop knows the bag. Both are read out when another bag or size changes them.
 */
export function HowToOrder({ locale, words, contact, code, size }: HowToOrderProps) {
  return (
    <div className="flex flex-wrap items-center justify-between gap-x-6 gap-y-4 rounded-card border border-hair-strong px-5 py-[1.1rem]">
      <div className="grid gap-1">
        <p className="font-semibold">{words.soon}</p>
        <p className="text-sm text-pretty text-muted">{words.soonText}</p>
        <p role="status" className="mt-1">
          <span className="text-sm text-muted">{words.code}:</span>{' '}
          {/* Left to right whatever the page: Arabic digits around a hyphen would otherwise change places,
              and the code would not be the one on the label. */}
          <bdo dir="ltr" translate="no" className="text-lg font-semibold">
            {codeIn(locale, code)}
          </bdo>
          {size && ' '}
          {size && (
            <span className="block text-sm text-muted">
              {words.size}: <LocalText value={size} locale={locale} />
            </span>
          )}
        </p>
      </div>
      <Link href={links.contact(locale)} className={mainLink}>
        {contact}
      </Link>
    </div>
  );
}
