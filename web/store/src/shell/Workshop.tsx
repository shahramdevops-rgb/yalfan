import Link from 'next/link';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { numberIn } from '../i18n/numbers';
import { textLink } from './linkStyles';

interface WorkshopProps {
  locale: Locale;
  words: Messages['workshop'];
  /** The link under its heading: to the story on the first page, to the bags on the story's own. */
  next: { href: string; text: string };
}

/**
 * The workshop's three steps on the tint, at the foot of the first page and of the story's (task 11.3c), as
 * drawn. They are numbered because they follow one another. The drawing's photo beside them comes with the photos (11.4); until then
 * the heading stands in its place.
 */
export function Workshop({ locale, words, next }: WorkshopProps) {
  const steps = [
    { name: words.cutting, text: words.cuttingText },
    { name: words.sewing, text: words.sewingText },
    { name: words.checking, text: words.checkingText },
  ];
  return (
    <section aria-labelledby="workshop" className="mt-page-end bg-tint py-[clamp(2.5rem,6vw,5.5rem)]">
      <div className="wrap grid gap-x-[clamp(2rem,6vw,5rem)] gap-y-8 wide:grid-cols-[1.1fr_1fr]">
        <div className="grid content-start justify-items-start gap-4">
          <h2 id="workshop" className="display text-section leading-[1.35] text-balance">
            {words.title}
          </h2>
          <Link href={next.href} className={textLink}>
            {next.text}
          </Link>
        </div>
        <ol className="grid gap-6">
          {steps.map((step, index) => (
            <li
              key={step.name}
              className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-[0.2rem] border-t border-hair-strong pt-[1.1rem]"
            >
              <span
                aria-hidden="true"
                className="row-span-2 display text-2xl leading-[1.3] text-accent lining-nums tabular-nums"
              >
                {numberIn(locale, index + 1)}
              </span>
              <h3 className="display text-xl font-medium">{step.name}</h3>
              <p className="text-[0.9375rem] text-ink-soft">{step.text}</p>
            </li>
          ))}
        </ol>
      </div>
    </section>
  );
}
