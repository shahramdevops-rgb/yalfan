import type { ReactNode } from 'react';

/** One line of a work order's summary: what it is, and beside it (under it on a phone) what it says. */
export function SummaryRow({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-0.5 sm:flex-row sm:gap-6">
      <dt className="text-sm text-muted sm:w-24 sm:shrink-0 sm:pt-0.5">{label}</dt>
      <dd className="text-ink">{children}</dd>
    </div>
  );
}
