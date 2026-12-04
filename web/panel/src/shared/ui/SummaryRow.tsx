import type { ReactNode } from 'react';

interface SummaryRowProps {
  label: string;
  children: ReactNode;
  /** Beside it on a phone too: the short values of a dialog, which is then read without scrolling. */
  beside?: boolean;
}

/** One line of a summary, in a `dl`: what it is, and beside it (under it on a phone) what it says. */
export function SummaryRow({ label, children, beside = false }: SummaryRowProps) {
  return (
    <div className={beside ? 'flex gap-4 sm:gap-6' : 'flex flex-col gap-0.5 sm:flex-row sm:gap-6'}>
      <dt className={`text-sm text-muted sm:w-24 sm:pt-0.5 ${beside ? 'w-20 shrink-0 pt-0.5' : 'sm:shrink-0'}`}>
        {label}
      </dt>
      <dd className="min-w-0 text-ink">{children}</dd>
    </div>
  );
}
