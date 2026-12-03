import type { ReactNode } from 'react';
import { createPortal } from 'react-dom';

/**
 * What the page prints in place of itself (task 2.9d, ADR 0003 point 23): never seen on the screen, and
 * while it is in the page, printing prints it alone, on its own paper, whether from a button or with
 * Ctrl+P. It stands beside the panel's root, not inside it, so nothing of the panel's frame takes room
 * on the paper. The paper's size and the rest are in index.css; another document brings its own name
 * there.
 */
export function PrintSheet({ paper, children }: { paper: 'a5'; children: ReactNode }) {
  return createPortal(
    <div className="print-sheet" data-paper={paper}>
      {children}
    </div>,
    document.body,
  );
}
