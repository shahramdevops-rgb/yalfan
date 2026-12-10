import type { ReactNode } from 'react';

/**
 * What is wrong with one field, under it, announced by screen readers as soon as it appears. A
 * refused save puts the focus on the first field that has one (ADR 0031).
 */
export function FieldError({ id, children }: { id?: string; children: ReactNode }) {
  return (
    <p id={id} role="alert" data-field-error className="text-sm text-danger">
      {children}
    </p>
  );
}
