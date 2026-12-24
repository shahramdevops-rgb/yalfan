import type { ReactNode } from 'react';
import { Link } from 'react-router';
import { buttonClass } from '@yalfan/shared/ui/buttonStyle';

/**
 * A link to another page that looks like a button, such as «مدل جدید». A link and not a button,
 * so the browser's own ways of following a link (a new tab, the address on hover) still work. In a
 * list's row (`inRow`) it is smaller, and takes no height of its own from the row.
 */
export function ButtonLink({
  to,
  variant = 'primary',
  inRow = false,
  children,
}: {
  to: string;
  variant?: 'primary' | 'secondary';
  inRow?: boolean;
  children: ReactNode;
}) {
  return (
    <Link to={to} className={buttonClass(variant, inRow ? '-my-2' : '', inRow)}>
      {children}
    </Link>
  );
}

/** A quiet link in the workshop's colour: «بازگشت به فهرست», «تاریخچه». */
export function TextLink({ to, children }: { to: string; children: ReactNode }) {
  return (
    <Link
      to={to}
      className="rounded-sm text-sm text-brand hover:underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-brand"
    >
      {children}
    </Link>
  );
}
