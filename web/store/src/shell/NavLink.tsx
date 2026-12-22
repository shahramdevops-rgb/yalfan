'use client';

import Link from 'next/link';
import { usePathname, useSearchParams } from 'next/navigation';
import type { ReactNode } from 'react';
import { leadsHere } from './links';

// The header's links, in its row and in the phone's menu. Each knows whether it leads to the page
// that is open, which only the browser's address says: the header is drawn by the layout, and a
// layout is handed no query.

interface NavLinkProps {
  href: string;
  children: ReactNode;
}

function useCurrent(href: string): 'page' | undefined {
  const here = leadsHere(href, usePathname(), useSearchParams());
  return here ? 'page' : undefined;
}

/** A link in the header's row: its words, and a line under them that grows from the middle, and stays under the page that is open. */
export function NavLink({ href, children }: NavLinkProps) {
  return (
    <Link
      href={href}
      aria-current={useCurrent(href)}
      className="relative py-[0.4rem] whitespace-nowrap text-ink-soft transition-colors duration-300 ease-store after:absolute after:inset-x-0 after:bottom-[0.1rem] after:h-px after:scale-x-0 after:bg-accent after:transition-transform after:duration-500 after:ease-store after:content-[''] hover:text-ink hover:after:scale-x-100 aria-[current]:text-ink aria-[current]:after:scale-x-100"
    >
      {children}
    </Link>
  );
}

/** A row of the phone's menu, with a hairline under it; a link, so not in the headings' bold. */
export function MenuLink({ href, children }: NavLinkProps) {
  return (
    <Link
      href={href}
      aria-current={useCurrent(href)}
      className="flex items-center border-b border-hair py-[0.95rem] text-lg font-medium transition-colors duration-300 ease-store hover:text-olive"
    >
      {children}
    </Link>
  );
}
