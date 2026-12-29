'use client';

import { useOptimistic, type FormEvent } from 'react';
import type { Locale } from '../i18n/locales';
import { numberIn } from '../i18n/numbers';
import { Icon } from '../shell/Icon';
import { setCount } from './actions';
import { useChange } from './useChange';

interface CountChoiceProps {
  /** The bag as the cart names it (`bagText`). */
  bag: string;
  count: number;
  /** The most of one bag. */
  most: number;
  locale: Locale;
  words: { count: string; fewer: string; more: string; failed: string };
}

/**
 * How many of a bag, one fewer and one more. The number changes under the finger and the total after the server's answer, so
 * three quick taps are three more. The two at an end are only marked so, never switched off: a button that goes off under the
 * keyboard's focus loses it.
 */
export function CountChoice({ bag, count, most, locale, words }: CountChoiceProps) {
  const [shown, show] = useOptimistic(count);
  const { send, failed } = useChange(setCount, bag);
  const change = (event: FormEvent<HTMLFormElement>) => {
    send(event, { first: (form) => show(Math.min(Math.max(Number(form.get('count')), 1), most)) });
  };
  return (
    <form action={setCount} onSubmit={change} role="group" aria-label={words.count} className="grid gap-2">
      <input type="hidden" name="bag" value={bag} />
      <div className="inline-flex items-center justify-self-start rounded-full border border-hair-strong">
        <button
          type="submit"
          name="count"
          value={shown - 1}
          aria-label={words.fewer}
          aria-disabled={shown <= 1}
          className={step}
        >
          <Icon name="minus" className="size-4" />
        </button>
        <output className="min-w-7 text-center font-semibold">{numberIn(locale, shown)}</output>
        <button
          type="submit"
          name="count"
          value={shown + 1}
          aria-label={words.more}
          aria-disabled={shown >= most}
          className={step}
        >
          <Icon name="plus" className="size-4" />
        </button>
      </div>
      {failed && (
        <p role="alert" className="text-sm text-pretty text-ink-soft">
          {words.failed}
        </p>
      )}
    </form>
  );
}

const step =
  'inline-grid size-11 cursor-pointer place-items-center rounded-full transition-colors duration-300 ease-store hover:bg-tint aria-disabled:cursor-default aria-disabled:text-muted/50 aria-disabled:hover:bg-transparent';
