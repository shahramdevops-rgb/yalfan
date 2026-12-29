import Link from 'next/link';
import { BagPhoto } from '../catalog/BagPhoto';
import { patternText } from '../catalog/cards';
import { LocalText } from '../catalog/LocalText';
import { PatternName } from '../catalog/PatternName';
import { cartWords } from '../i18n/cart';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { codeIn, fill, numberIn } from '../i18n/numbers';
import { links } from '../shell/links';
import { bagText, mostOfOne } from './cart';
import { CountChoice } from './CountChoice';
import type { ShownLine } from './lines';
import { TakeOut } from './TakeOut';

interface CartRowProps {
  shown: ShownLine;
  locale: Locale;
  words: Messages;
  /** The page's heading, which has the focus once the row is taken out. */
  heading: string;
}

/** How wide a row's photo is, at both widths (`grid-cols` below), for the file the browser asks for. */
const photoSizes = '(min-width: 56.25rem) 104px, 88px';

/**
 * A bag in the cart: its photo and name, which open its page in that size, its code to be said on the telephone, how many, and
 * what they cost. One that cannot be bought now says why in place of its number and its price, its photo faint, and
 * can only be taken out.
 */
export function CartRow({ shown, locale, words, heading }: CartRowProps) {
  const { line, state, bag, pattern, size, amount } = shown;
  const code = codeIn(locale, `${line.number}-${line.key}`);
  const name =
    bag && pattern
      ? `${bag.name.text} ${patternText(pattern, locale, words)}`.trim()
      : fill(cartWords.goneName, { code });
  const text = bagText(line);
  const [photo] = pattern?.photos ?? [];
  const href = links.bag(locale, line.number, line.key, size?.place);
  const price = (rial: number) => fill(words.price.amount, { n: numberIn(locale, rial) });
  return (
    <li className="grid grid-cols-[5.5rem_minmax(0,1fr)] gap-x-4 border-b border-hair-strong py-5 wide:grid-cols-[6.5rem_minmax(0,1fr)] wide:gap-x-6">
      <div className="aspect-[4/5] overflow-hidden rounded-thumb bg-tint">
        {photo && (
          // The name beside it is the same way: one stop of the keyboard, read once.
          <Link href={href} prefetch={false} tabIndex={-1} aria-hidden="true">
            <BagPhoto
              photo={photo}
              sizes={photoSizes}
              alt=""
              className={`block size-full object-cover ${state === 'ready' ? '' : 'opacity-45'}`}
            />
          </Link>
        )}
      </div>
      <div className="grid content-start gap-3">
        <div className="grid gap-[0.1rem]">
          <h2 className="leading-[1.5] font-semibold wrap-break-word">
            {bag && pattern ? (
              <Link href={href} prefetch={false} className="transition-colors duration-300 ease-store hover:text-olive">
                <LocalText value={bag.name} locale={locale} />{' '}
                <span className="font-normal text-muted">
                  <PatternName pattern={pattern} locale={locale} words={words} />
                </span>
              </Link>
            ) : (
              name
            )}
          </h2>
          {bag && (
            <p className="flex flex-wrap gap-x-4 text-caption text-muted">
              {size && (
                <span>
                  {words.bag.size}: <LocalText value={size.option.name} locale={locale} />
                </span>
              )}
              <span>
                {words.bag.code}:{' '}
                <bdo dir="ltr" translate="no">
                  {code}
                </bdo>
              </span>
            </p>
          )}
        </div>
        {state !== 'ready' && <p className="text-sm font-medium text-pretty">{cartWords.states[state]}</p>}
        <div className="flex flex-wrap items-center gap-x-5 gap-y-1">
          {state === 'ready' && (
            <CountChoice
              bag={text}
              count={line.count}
              most={mostOfOne}
              locale={locale}
              words={{
                count: fill(cartWords.count, { name }),
                fewer: cartWords.fewer,
                more: cartWords.more,
                failed: cartWords.failed,
              }}
            />
          )}
          <TakeOut
            bag={text}
            then={heading}
            words={{
              remove: cartWords.remove,
              name: fill(cartWords.removeName, { name }),
              failed: cartWords.failed,
            }}
          />
          {amount !== null && bag && bag.price !== null && (
            <p className="ms-auto text-end leading-[1.6] font-semibold whitespace-nowrap text-olive">
              {price(amount)}
              {line.count > 1 && (
                <span className="block text-caption font-normal text-muted">
                  {fill(cartWords.each, { price: price(bag.price) })}
                </span>
              )}
            </p>
          )}
        </div>
      </div>
    </li>
  );
}
