import Link from 'next/link';
import type { ReactNode } from 'react';
import { textLink } from './linkStyles';

interface SectionHeadProps {
  /** The heading's id, which names its section. */
  id: string;
  children: ReactNode;
  /** The way to all of what the section shows some of, at the other end of the line. */
  next?: { href: string; text: string };
}

/**
 * A part of the first page by its name, as drawn in the second look (`.sec-head`): the heading in bold and,
 * across from it, where it goes on. No small label over the heading, which the drawing has: it said the
 * heading again, and is one of the tells removed in 11.0b.
 */
export function SectionHead({ id, children, next }: SectionHeadProps) {
  return (
    <div className="mb-[clamp(1.25rem,3vw,2.25rem)] flex flex-wrap items-baseline justify-between gap-x-6 gap-y-1">
      <h2 id={id} className="display text-page-title leading-[1.3] text-balance">
        {children}
      </h2>
      {next && (
        <Link href={next.href} className={`${textLink} py-1`}>
          {next.text}
        </Link>
      )}
    </div>
  );
}
