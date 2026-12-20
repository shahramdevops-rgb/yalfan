'use client';

import { useRef, type MouseEvent, type ReactNode } from 'react';
import { RoundButton } from './RoundButton';
import { closeFromOutside } from './sheets';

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
    closeFromOutside(event);
    if ((event.target as HTMLElement).closest('a')) {
      event.currentTarget.close();
    }
  };

  return (
    <>
      <RoundButton
        icon="menu"
        label={label}
        aria-haspopup="dialog"
        onClick={() => sheet.current?.showModal()}
        className="-ms-2 wide:hidden"
      />
      <dialog
        ref={sheet}
        aria-label={label}
        onClick={closeOnLinkOrOutside}
        className="inset-x-0 top-auto bottom-0 m-0 max-h-[88dvh] w-full max-w-none overflow-y-auto overscroll-contain rounded-t-2xl bg-canvas text-ink backdrop:bg-ink/35 open:animate-sheet-up"
      >
        <div className="flex items-center justify-between border-b border-hair py-3 ps-5 pe-3">
          {head}
          <RoundButton icon="close" label={closeLabel} onClick={() => sheet.current?.close()} />
        </div>
        <div className="grid gap-7 p-5 pb-[max(1.25rem,env(safe-area-inset-bottom))]">{children}</div>
      </dialog>
    </>
  );
}
