import type { ReactNode } from 'react';
import { directionOf } from '../i18n/locales';
import type { StoreText } from '../catalog/catalog';

/** A part of the page: its name, and the store's own sentence or the workshop's text from the panel. */
export interface TextPart {
  name: string;
  text: string | StoreText;
  /** The store's own sentence under the workshop's text, where it has one (ADR 0100). */
  also?: string;
}

interface TextPageProps {
  id: string;
  title: string;
  lead: string;
  parts: readonly TextPart[];
}

/**
 * A page of words alone, the terms and the privacy page (task 11.7, ADR 0097), laid out as the contact page is: its
 * title and what it is about at the side, then each part on a hairline, its name beside what it says, so whoever comes
 * with one question finds it by the names without reading the rest.
 */
export function TextPage({ id, title, lead, parts }: TextPageProps) {
  return (
    <section
      aria-labelledby={id}
      className="wrap grid items-start gap-x-[clamp(2rem,6vw,5rem)] gap-y-8 pt-[clamp(1.5rem,3.5vw,2.75rem)] pb-page-end wide:grid-cols-[1fr_1.7fr] wide:pt-[clamp(2.5rem,6vw,5.5rem)]"
    >
      <div className="grid content-start gap-4 wide:sticky wide:top-[calc(var(--header-height)+1.5rem)]">
        <h1
          id={id}
          className="display text-headline leading-[1.3] text-balance en:font-mark en:leading-[1.05] en:font-medium"
        >
          {title}
        </h1>
        <p className="max-w-[24rem] text-pretty text-ink-soft">{lead}</p>
      </div>
      <div className="grid">
        {parts.map(({ name, text, also }) => (
          <section
            key={name}
            className="grid gap-x-8 gap-y-1 border-t border-hair-strong py-[1.35rem] wide:grid-cols-[10rem_1fr]"
          >
            <h2 className="font-semibold text-balance">{name}</h2>
            <div className="grid gap-1">
              <Words text={text} />
              {also && <Words text={also} />}
            </div>
          </section>
        ))}
      </div>
    </section>
  );
}

function Words({ text }: { text: string | StoreText }): ReactNode {
  const look = 'max-w-[38rem] text-pretty text-ink-soft';
  if (typeof text === 'string') {
    return <p className={look}>{text}</p>;
  }
  // In the lines the workshop typed, and in the language it wrote them in, as under a bag (BagNotes).
  return (
    <p lang={text.lang} dir={directionOf(text.lang)} className={`${look} wrap-break-word whitespace-pre-line`}>
      {text.text}
    </p>
  );
}
