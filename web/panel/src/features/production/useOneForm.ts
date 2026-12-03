import { useState } from 'react';

/** The forms a work order's page opens inside itself; a correction is named by its check. */
export type PageForm = 'move' | 'cancel' | 'credit' | `correct:${string}`;

/** What a form on the page, and the buttons that open the others, share. */
export interface OneForm {
  /** The form open now, or none. */
  open: PageForm | null;
  show: (form: PageForm) => void;
  close: () => void;
  /** A form is being saved: the other forms' buttons wait for it. */
  busy: boolean;
  setBusy: (busy: boolean) => void;
}

/**
 * The one form open on a page with several (task 2.9c): opening one closes the other, and while one
 * is saved none is opened, so no two saves of the page can meet and it needs no line of saves (ADR
 * 0035 point 20). A form belongs to the revision it was opened from: once the record has another,
 * it was filled in from what the page no longer shows, so it closes (the page says why).
 */
export function useOneForm(revision: number): OneForm {
  const [opened, setOpened] = useState<{ form: PageForm; revision: number } | null>(null);
  const [busy, setBusy] = useState(false);

  return {
    open: opened?.revision === revision ? opened.form : null,
    show: (form) => setOpened({ form, revision }),
    close: () => setOpened(null),
    busy,
    setBusy,
  };
}
