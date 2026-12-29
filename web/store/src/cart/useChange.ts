'use client';

import { unstable_isUnrecognizedActionError as isUnrecognizedActionError } from 'next/navigation';
import { useState, useTransition, type FormEvent } from 'react';

/**
 * Sends one of the cart's forms without leaving the page. The form's `action` is the same, for a browser with no
 * script. A line that broke, or a server that did not answer, is said beside the button and not by the error page, which
 * an action that fails otherwise opens. A page still open from before a release asks for what the new server has not:
 * it is loaded again.
 */
export function useChange(action: (form: FormData) => Promise<void>, bag: string) {
  const [changing, start] = useTransition();
  // The bag it was said of: the same button is another bag's once another is chosen.
  const [failedBag, setFailedBag] = useState<string | null>(null);

  /** `first` runs at once, to show the change before the answer; `done` once it is made. */
  function send(
    event: FormEvent<HTMLFormElement>,
    { first, done }: { first?: (form: FormData) => void; done?: () => void } = {},
  ) {
    event.preventDefault();
    const form = new FormData(event.currentTarget, (event.nativeEvent as SubmitEvent).submitter);
    setFailedBag(null);
    start(async () => {
      first?.(form);
      try {
        await action(form);
        done?.();
      } catch (error) {
        if (isUnrecognizedActionError(error)) {
          window.location.reload();
        } else {
          start(() => setFailedBag(bag));
        }
      }
    });
  }

  return { send, changing, failed: failedBag === bag };
}
