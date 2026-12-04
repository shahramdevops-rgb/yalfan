import { useState } from 'react';

/** What a form on the page, and the buttons that open the others, share. */
export interface OneForm<Form extends string> {
  /** The form open now, or none. */
  open: Form | null;
  show: (form: Form) => void;
  close: () => void;
  /** A form is being saved: the other forms' buttons wait for it. */
  busy: boolean;
  setBusy: (busy: boolean) => void;
}

/**
 * The one form open on a page with several (a work order's page, 2.9c; an account, 2.10): opening one
 * closes the other, and while one is saved none is opened, so no two saves of the page can meet and
 * it needs no line of saves (ADR 0035 point 20). A form belongs to the revision it was opened from:
 * once the record has another, it was filled in from what the page no longer shows, so it closes
 * (the page says why). `Form` names the page's forms.
 */
export function useOneForm<Form extends string>(revision: number): OneForm<Form> {
  const [opened, setOpened] = useState<{ form: Form; revision: number } | null>(null);
  const [busy, setBusy] = useState(false);

  return {
    open: opened?.revision === revision ? opened.form : null,
    show: (form) => setOpened({ form, revision }),
    close: () => setOpened(null),
    busy,
    setBusy,
  };
}
