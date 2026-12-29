'use client';

import { useChange } from '../cart/useChange';
import { textLink } from '../shell/linkStyles';
import { logOut } from './actions';

interface LogOutProps {
  words: { logOut: string; failed: string };
  /** Where the focus goes once the button is gone: the page's heading, by its id. */
  then: string;
}

export function LogOut({ words, then }: LogOutProps) {
  const { send, changing, failed } = useChange(logOut, 'login');
  return (
    <form
      action={logOut}
      onSubmit={(event) => {
        send(event, { done: () => document.getElementById(then)?.focus({ preventScroll: true }) });
      }}
      className="grid gap-2"
    >
      <button
        type="submit"
        className={`${textLink} min-h-11 justify-self-start text-sm text-ink-soft ${changing ? 'opacity-60 delay-150' : ''}`}
      >
        {words.logOut}
      </button>
      {failed && (
        <p role="alert" className="text-sm text-pretty text-ink-soft">
          {words.failed}
        </p>
      )}
    </form>
  );
}
