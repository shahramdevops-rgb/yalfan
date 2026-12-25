import { BagPhoto } from '../catalog/BagPhoto';
import type { StorePage } from '../catalog/catalog';
import { NoPhoto } from '../catalog/NoPhoto';
import { sizesIn, stepFrame } from '../catalog/photos';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { numberIn } from '../i18n/numbers';
import { SectionHead } from './SectionHead';

interface WorkshopProps {
  locale: Locale;
  words: Messages['workshop'];
  /** The workshop's own photos of its steps, or nothing when the catalog cannot be read. */
  photos: Pick<StorePage, 'cutting' | 'sewing' | 'checking'> | null;
  /** The link across from its heading: to the story on the first page, to the bags on the story's own. */
  next: { href: string; text: string };
}

/**
 * The workshop's three steps in a box of the tint with a stitched line along its top, on the first page and at
 * the foot of the story's (task 11.4h), as drawn in the second look. Numbered because they follow one another.
 * Each shows the photo the workshop put in for it (ADR 0087); before it has put any in, the words stand alone,
 * and once some are in, a step without one shows the woven ground, so the three stay in line.
 */
export function Workshop({ locale, words, photos, next }: WorkshopProps) {
  const steps = [
    { name: words.cutting, text: words.cuttingText, photo: photos?.cutting },
    { name: words.sewing, text: words.sewingText, photo: photos?.sewing },
    { name: words.checking, text: words.checkingText, photo: photos?.checking },
  ];
  const pictured = steps.some((step) => step.photo);
  return (
    <section aria-labelledby="workshop" className="wrap pt-page-end">
      <div className="rounded-panel border-t-2 border-dashed border-gold/55 bg-tint p-[clamp(1.5rem,5vw,4rem)]">
        <SectionHead id="workshop" next={next}>
          {words.title}
        </SectionHead>
        <ol className="grid gap-x-[clamp(1.5rem,3vw,2.5rem)] gap-y-8 wide:grid-cols-3">
          {steps.map((step, index) => (
            <li key={step.name} className="grid content-start gap-1">
              {pictured && (
                <div className="relative mb-4 aspect-[16/10] overflow-hidden rounded-card bg-canvas">
                  {step.photo ? (
                    // The step under it says what it shows.
                    <BagPhoto
                      photo={step.photo}
                      sizes={sizesIn(stepFrame, step.photo)}
                      alt=""
                      className="absolute inset-0 size-full object-cover"
                    />
                  ) : (
                    <NoPhoto />
                  )}
                </div>
              )}
              <span aria-hidden="true" className="display text-xl leading-[1.3] text-accent lining-nums tabular-nums">
                {numberIn(locale, index + 1)}
              </span>
              <h3 className="display text-lg font-semibold">{step.name}</h3>
              <p className="max-w-[34rem] text-[0.9375rem] text-pretty text-ink-soft">{step.text}</p>
            </li>
          ))}
        </ol>
      </div>
    </section>
  );
}
