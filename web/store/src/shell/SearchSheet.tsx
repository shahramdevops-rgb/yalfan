'use client';

import { useRef, type KeyboardEvent } from 'react';
import { RoundButton } from './RoundButton';
import { closeFromOutside } from './sheets';
import { useSearchField, type SearchProps } from './useSearchField';

interface SearchSheetProps extends SearchProps {
  closeLabel: string;
}

/**
 * The search on a phone, as drawn: a sign in the header that brings a sheet down from the top of the
 * screen, above the phone's own keyboard, with the one field and the focus in it. As the menu, it is
 * the browser's own <dialog> (ADR 0030): Esc, its close button or a tap outside closes it, and the
 * focus returns to the sign. Searching closes it, and the list opens behind.
 */
export function SearchSheet({ closeLabel, ...search }: SearchSheetProps) {
  const { label } = search;
  const sheet = useRef<HTMLDialogElement>(null);
  const { form, field, pending, focus } = useSearchField(search, () => sheet.current?.close());

  // In the tap itself, or an iPhone does not bring its keyboard up.
  const open = () => {
    sheet.current?.showModal();
    focus();
  };

  // At once: in a search field, the browser's own Esc first empties it, and only a second one closes.
  const closeOnEsc = (event: KeyboardEvent) => {
    if (event.key === 'Escape') {
      event.preventDefault();
      sheet.current?.close();
    }
  };

  return (
    <>
      <RoundButton
        icon="search"
        label={label}
        aria-haspopup="dialog"
        onClick={open}
        className={`ms-auto -me-2 wide:hidden ${pending ? 'opacity-40 delay-150' : ''}`}
      />
      <dialog
        ref={sheet}
        aria-label={label}
        onClick={closeFromOutside}
        className="inset-x-0 top-0 bottom-auto m-0 w-full max-w-none rounded-b-2xl bg-canvas text-ink backdrop:bg-ink/35 open:animate-sheet-down"
      >
        <form {...form} className="px-5 pt-[max(1.25rem,env(safe-area-inset-top))] pb-6">
          <div className="flex items-center gap-1 border-b border-hair-strong transition-colors duration-300 ease-store has-[input:focus-visible]:border-ink">
            <RoundButton icon="search" type="submit" label={label} className="-ms-3" />
            <input
              {...field}
              onKeyDown={closeOnEsc}
              className="min-h-13 w-full min-w-0 flex-1 bg-transparent text-xl outline-none placeholder:text-muted"
            />
            <RoundButton icon="close" label={closeLabel} onClick={() => sheet.current?.close()} className="-me-3" />
          </div>
        </form>
      </dialog>
    </>
  );
}
