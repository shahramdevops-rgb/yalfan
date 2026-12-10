import type { ReactNode } from 'react';
import { Link, useLocation, useNavigate } from 'react-router';
import { t } from '../i18n/fa';

const linkStyle =
  'rounded-sm text-brand hover:text-brand-strong hover:underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-brand';

/** A link on a line of its own, tall enough for a thumb (44 px). */
export const thumbLink = `inline-flex min-h-11 items-center self-start ${linkStyle}`;

/** Where a link of the app was followed from, so the page it opens can go back to it. */
interface CameFrom {
  from?: string;
}

/** A link to another page of the app, which remembers where it was followed from (`BackLink`). */
export function AppLink({ to, className, children }: { to: string; className?: string; children: ReactNode }) {
  const location = useLocation();
  return (
    <Link to={to} state={{ from: location.pathname } satisfies CameFrom} className={className ?? linkStyle}>
      {children}
    </Link>
  );
}

/**
 * «بازگشت» at the top of a page: back to where he came from, as the phone's own back does, so the
 * page he left is found as he left it; opened from outside the app, to `to`, the page above it. A
 * link either way, large enough for a thumb.
 */
export function BackLink({ to }: { to: string }) {
  const location = useLocation();
  const navigate = useNavigate();
  const from = (location.state as CameFrom | null)?.from;

  return (
    <Link
      to={from ?? to}
      onClick={(event) => {
        if (from !== undefined) {
          event.preventDefault();
          void navigate(-1);
        }
      }}
      className={thumbLink}
    >
      {t('nav.back')}
    </Link>
  );
}
