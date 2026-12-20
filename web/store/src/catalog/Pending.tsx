'use client';

import { useLinkStatus } from 'next/link';
import type { ReactNode } from 'react';

/**
 * The words of a link, quieter while the page it leads to is on its way, so a tap on a slow connection
 * is seen to have been taken. After a moment only, so a quick answer does not flicker.
 */
export function Pending({ children }: { children: ReactNode }) {
  const { pending } = useLinkStatus();
  return (
    <span className={`transition-opacity duration-300 ease-store ${pending ? 'opacity-50 delay-150' : ''}`}>
      {children}
    </span>
  );
}
