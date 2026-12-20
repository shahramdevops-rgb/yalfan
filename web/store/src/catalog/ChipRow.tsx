'use client';

import { useEffect, useRef, type ReactNode } from 'react';

interface ChipRowProps {
  label: string;
  children: ReactNode;
}

/**
 * A row of chips: on a phone it is swiped sideways, to the screen's own edges (one after its label
 * starts at the label), so the bags stay near the top however many colours there are; on a computer
 * it wraps. The room around the chips keeps a
 * focused one's ring from being cut.
 *
 * A page opened with a choice far along the row (a link someone sent, the second page) would hide it,
 * and the visitor would wonder at so few bags: the row is brought to the first chip chosen, once, when
 * the page opens. Sideways only, never the page itself, which Back has just put in its place.
 */
export function ChipRow({ label, children }: ChipRowProps) {
  const row = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const chosen = row.current?.querySelector('[aria-current]');
    if (!row.current || !chosen) {
      return;
    }
    const view = row.current.getBoundingClientRect();
    const chip = chosen.getBoundingClientRect();
    if (chip.left < view.left || chip.right > view.right) {
      row.current.scrollBy({ left: chip.left + chip.width / 2 - (view.left + view.width / 2) });
    }
  }, []);

  return (
    <div
      ref={row}
      role="group"
      aria-label={label}
      className="-my-1 -me-(--pad) flex min-w-0 flex-1 [scrollbar-width:none] gap-[0.45rem] overflow-x-auto overscroll-x-contain py-1 pe-(--pad) whitespace-nowrap first:-ms-(--pad) first:ps-(--pad) wide:me-0 wide:flex-wrap wide:overflow-visible wide:pe-0 wide:first:ms-0 wide:first:ps-0 [&>*]:flex-none"
    >
      {children}
    </div>
  );
}
