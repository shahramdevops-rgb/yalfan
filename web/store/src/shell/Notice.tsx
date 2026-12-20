import type { ReactNode } from 'react';

interface NoticeProps {
  title: string;
  text: string;
  /** The way on: a link, or a button that tries again, with `textLink` as its class. */
  action: ReactNode;
}

/**
 * The quiet page of a page that could not be shown («پیدا نشد», an error): its title in the display
 * face, a line saying what happened and what to do, and the way on.
 */
export function Notice({ title, text, action }: NoticeProps) {
  return (
    <div className="pb-page-end">
      <div className="wrap grid justify-items-start gap-4 py-[clamp(3.5rem,10vw,7rem)]">
        <h1 className="display text-[clamp(1.6rem,1rem+2vw,2.4rem)] leading-[1.3] text-balance">{title}</h1>
        <p className="max-w-[34rem] text-ink-soft">{text}</p>
        <div className="mt-2">{action}</div>
      </div>
    </div>
  );
}
