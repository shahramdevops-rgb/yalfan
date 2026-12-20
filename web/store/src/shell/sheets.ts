import type { MouseEvent } from 'react';

/** Closes a sheet, the browser's own <dialog>, on a tap on the dimmed page around it, which is the dialog itself. */
export function closeFromOutside(event: MouseEvent<HTMLDialogElement>) {
  if (event.target === event.currentTarget) {
    event.currentTarget.close();
  }
}
