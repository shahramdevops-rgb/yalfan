'use client';

import { useRef, type MouseEvent, type ReactNode } from 'react';

interface MenuSheetProps {
  /** The button's and the sheet's name, in the page's language. */
  label: string;
  closeLabel: string;
  /** What stands at the top of the sheet, beside its close button: the wordmark. */
  head: ReactNode;
  children: ReactNode;
}

/**
 * The phone's menu: a button in the header that opens a sheet from the foot of the screen, the
 * browser's own <dialog> as in the panel (ADR 0030), so the keyboard stays inside it, Esc closes it
 * and the focus returns to the button. A tap outside it, or on any of its links, closes it too.
 */
export function MenuSheet({ label, closeLabel, head, children }: MenuSheetProps) {
  const sheet = useRef<HTMLDialogElement>(null);

  const closeOnLinkOrOutside = (event: MouseEvent<HTMLDialogElement>) => {
    const target = event.target as HTMLElement;
    if (target === event.currentTarget || target.closest('a')) {
      event.currentTarget.close();
    }
  };

  return (
    <>
      <button
        type="button"
        aria-label={label}
        aria-haspopup="dialog"
        onClick={() => sheet.current?.showModal()}
        className="-ms-2 inline-grid size-11 place-items-center rounded-full text-ink transition-colors duration-300 ease-store hover:bg-canvas-deep wide:hidden"
      >
        <svg viewBox="0 0 24 24" aria-hidden="true" className="size-[1.375rem] fill-none stroke-current stroke-[1.4]">
          <path d="M4 8.5h16M4 15.5h16" strokeLinecap="round" />
        </svg>
      </button>
      <dialog
        ref={sheet}
        aria-label={label}
        onClick={closeOnLinkOrOutside}
        className="inset-x-0 top-auto bottom-0 m-0 max-h-[88dvh] w-full max-w-none overflow-y-auto overscroll-contain rounded-t-2xl bg-canvas text-ink backdrop:bg-ink/35 open:animate-sheet-up"
      >
        <div className="flex items-center justify-between border-b border-hair py-3 ps-5 pe-3">
          {head}
          <button
            type="button"
            aria-label={closeLabel}
            onClick={() => sheet.current?.close()}
            className="inline-grid size-11 place-items-center rounded-full transition-colors duration-300 ease-store hover:bg-canvas-deep"
          >
            <svg
              viewBox="0 0 24 24"
              aria-hidden="true"
              className="size-[1.375rem] fill-none stroke-current stroke-[1.4]"
            >
              <path d="M6 6l12 12M18 6L6 18" strokeLinecap="round" />
            </svg>
          </button>
        </div>
        <div className="grid gap-7 p-5 pb-[max(1.25rem,env(safe-area-inset-bottom))]">{children}</div>
      </dialog>
    </>
  );
}
