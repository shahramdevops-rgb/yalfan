'use client';

import { useEffect, useRef, type ReactNode } from 'react';

interface ChipRowProps {
  label: string;
  children: ReactNode;
}

/**
 * A row of chips: on a phone it is swiped sideways, to the edges of what holds it (the screen's, or the
 * list's box of filters, which sets `--bleed` to its own room; one after its label starts at the label),
 * so the bags stay near the top however many colours there are (ADR 0064 point 10); on a computer it
 * wraps. The room around the chips keeps a focused one's ring from being cut.
 *
 * A page opened with a choice far along the row (a link someone sent, the second page) would hide it,
 * and the visitor would wonder at so few bags: the row is brought to the first chip chosen, once, when
 * the page opens. Sideways only, never the page itself, which Back has just put in its place. Measured once
 * the page's face has arrived, whose words are not as wide as the ones standing in for it: measured before,
 * on a slow connection, the chosen chip ended half out of sight. A row the visitor has moved by then stays.
 */
export function ChipRow({ label, children }: ChipRowProps) {
  const row = useRef<HTMLDivElement>(null);

  useEffect(() => {
    void document.fonts.ready.then(() => {
      // Null once the page has been left meanwhile.
      const chosen = row.current?.querySelector('[aria-current]');
      if (!row.current || !chosen || row.current.scrollLeft !== 0) {
        return;
      }
      const view = row.current.getBoundingClientRect();
      const chip = chosen.getBoundingClientRect();
      if (chip.left < view.left || chip.right > view.right) {
        row.current.scrollBy({ left: chip.left + chip.width / 2 - (view.left + view.width / 2) });
      }
    });
  }, []);

  return (
    <div
      ref={row}
      role="group"
      aria-label={label}
      className="-my-1 -me-(--bleed) flex min-w-0 flex-1 [scrollbar-width:none] gap-[0.45rem] overflow-x-auto overscroll-x-contain py-1 pe-(--bleed) whitespace-nowrap first:-ms-(--bleed) first:ps-(--bleed) wide:me-0 wide:flex-wrap wide:overflow-visible wide:pe-0 wide:first:ms-0 wide:first:ps-0 [&>*]:flex-none"
    >
      {children}
    </div>
  );
}
