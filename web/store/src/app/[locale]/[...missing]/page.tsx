import { notFound } from 'next/navigation';

/**
 * Any address under a language that no page of the store answers (/fa/xyz, /de/xyz): its "not found"
 * is drawn by src/app/[locale]/not-found.tsx, in that language and inside the store's header and
 * footer, rather than by Next.js's bare English one. Pages added later (11.3: /fa/bags) are matched
 * before this.
 */
export default function Missing() {
  notFound();
}
