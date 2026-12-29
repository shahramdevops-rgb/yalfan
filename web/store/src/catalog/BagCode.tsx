import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { codeIn } from '../i18n/numbers';
import type { StoreText } from './catalog';
import { LocalText } from './LocalText';

interface BagCodeProps {
  locale: Locale;
  words: Messages['bag'];
  /** The code of the bag chosen: the model's number and the bag's in it, «۱۰۹-۲» (task 11.4i). */
  code: string;
  /** The size chosen, said beside the code, which names the bag in every size; none for a model without. */
  size: StoreText | null;
}

/**
 * The bag's code and size, by which the workshop knows it on the telephone (the developer, 1405/09/29). Inside a region that
 * is read out when another bag or size changes them.
 */
export function BagCode({ locale, words, code, size }: BagCodeProps) {
  return (
    <span className="flex flex-wrap items-baseline gap-x-4">
      <span>
        <span className="text-sm text-muted">{words.code}:</span>{' '}
        {/* Left to right whatever the page: Arabic digits around a hyphen would otherwise change places,
            and the code would not be the one on the label. */}
        <bdo dir="ltr" translate="no" className="font-semibold wide:text-lg">
          {codeIn(locale, code)}
        </bdo>
      </span>
      {size && ' '}
      {size && (
        <span className="text-sm text-muted">
          {words.size}: <LocalText value={size} locale={locale} />
        </span>
      )}
    </span>
  );
}
