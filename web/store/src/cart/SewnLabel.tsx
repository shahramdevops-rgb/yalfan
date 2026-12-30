import type { ReactNode } from 'react';

/** The workshop's own label with its stitched line, where an amount stands: beside what it is of, and in sight while that is read. */
export function SewnLabel({ className = '', children }: { className?: string; children: ReactNode }) {
  return (
    <div
      className={`relative grid gap-5 rounded-thumb border border-hair bg-canvas px-7 py-7 shadow-lift before:pointer-events-none before:absolute before:inset-[7px] before:rounded-[0.3rem] before:border before:border-dashed before:border-gold/65 before:content-[''] wide:sticky wide:top-[calc(var(--header-height)+1.5rem)] ${className}`}
    >
      {children}
    </div>
  );
}
