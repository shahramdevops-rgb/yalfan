'use client';

import { textLink } from '../shell/linkStyles';
import { takeOut } from './actions';
import { useChange } from './useChange';

interface TakeOutProps {
  /** The bag as the cart names it (`bagText`). */
  bag: string;
  /** `name` is the bag's, for a screen reader: every line has this button. */
  words: { remove: string; name: string; failed: string };
  /** Where the focus goes once the line is gone, and the button with it: the page's heading, by its id. */
  then: string;
}

/** Takes a bag out of the cart, however many of it: not asked about first, since it is put back as easily. */
export function TakeOut({ bag, words, then }: TakeOutProps) {
  const { send, changing, failed } = useChange(takeOut, bag);
  return (
    <form
      action={takeOut}
      onSubmit={(event) => {
        send(event, { done: () => document.getElementById(then)?.focus({ preventScroll: true }) });
      }}
      className="grid gap-2"
    >
      <input type="hidden" name="bag" value={bag} />
      <button
        type="submit"
        aria-label={words.name}
        className={`${textLink} min-h-11 justify-self-start text-sm text-ink-soft ${changing ? 'opacity-60 delay-150' : ''}`}
      >
        {words.remove}
      </button>
      {failed && (
        <p role="alert" className="text-sm text-pretty text-ink-soft">
          {words.failed}
        </p>
      )}
    </form>
  );
}
