import type { ReactNode } from 'react';
import { createPortal } from 'react-dom';
import { t } from '../i18n/fa';

/** The papers the panel prints, each named in index.css with its size (ADR 0003 point 27, ADR 0040 points 34 and 36). */
export type Paper = 'a5' | 'a4';

/**
 * What the page prints in place of itself (task 2.9d, ADR 0003 point 23): never seen on the screen, and
 * while it is in the page, printing prints it alone, on its own paper, whether from a button or with
 * Ctrl+P. It stands beside the panel's root, not inside it, so nothing of the panel's frame takes room
 * on the paper. A page gives one at a time, since every sheet in it would be printed. The paper's size
 * and the rest are in index.css; another document brings its own name there.
 */
export function PrintSheet({ paper, children }: { paper: Paper; children: ReactNode }) {
  return createPortal(
    <div className="print-sheet" data-paper={paper}>
      {children}
    </div>,
    document.body,
  );
}

/** The top of every paper: the workshop's name, and what the paper is, large, since it is found by it. */
export function PaperHeader({ title }: { title: string }) {
  return (
    <header className="flex items-end justify-between gap-4 border-b-2 border-ink pb-3">
      <span className="text-lg font-bold">{t('paper.workshop')}</span>
      <span className="shrink-0 text-3xl font-bold">{title}</span>
    </header>
  );
}
