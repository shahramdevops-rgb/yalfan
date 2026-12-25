import Link from 'next/link';
import { ViewTransition } from 'react';
import type { Locale } from '../i18n/locales';
import type { Messages } from '../i18n/messages';
import { links } from '../shell/links';
import { mainLink, textLink } from '../shell/linkStyles';
import { BagPhoto } from './BagPhoto';
import type { TopPhoto } from './home';
import { LocalText } from './LocalText';
import { NoPhoto } from './NoPhoto';
import { sizesIn, topFrame } from './photos';
import { growsWhenOpened, photoName } from './transitions';

interface HomeTopProps {
  top: TopPhoto | null;
  /** The bag at the top is not among the newest below, so its photo may grow into its page as theirs do. */
  alone: boolean;
  locale: Locale;
  words: Messages;
}

/**
 * The top of the first page, as drawn in the second look (task 11.4h): the headline with two ways on, beside
 * one tall photo with the label sewn on it, the one bold thing on the page. The photo is the workshop's own
 * (ADR 0087), its label saying whose bags these are, or the newest bag's, which it opens, its label naming it.
 */
export function HomeTop({ top, alone, locale, words }: HomeTopProps) {
  const { home } = words;
  const card = top?.card;
  return (
    <section
      aria-labelledby="headline"
      className="wrap grid items-center gap-x-[clamp(2rem,5vw,4.5rem)] gap-y-9 pt-[clamp(1.75rem,4vw,3.5rem)] wide:grid-cols-[1.05fr_0.95fr]"
    >
      <div className="grid justify-items-start gap-5">
        <h1
          id="headline"
          className="display text-headline leading-[1.3] text-balance en:font-mark en:leading-[1.08] en:font-semibold"
        >
          {home.headline}
        </h1>
        <p className="max-w-[31rem] text-pretty text-ink-soft">{home.lead}</p>
        <div className="mt-2 flex flex-wrap items-center gap-x-7 gap-y-3">
          <Link href={links.bags(locale)} className={mainLink}>
            {home.seeAllBags}
          </Link>
          <Link href={links.story(locale)} className={`${textLink} py-1`}>
            {home.meet}
          </Link>
        </div>
      </div>
      {card ? (
        <Link href={links.bag(locale, card.number, card.key)} className="group relative block rounded-panel">
          <ViewTransition name={alone ? photoName('home', card.number, card.key) : undefined} {...growsWhenOpened}>
            <div className={frame}>
              <div className="absolute inset-0 transition-transform duration-550 ease-store group-hover:scale-[1.04] group-focus-visible:scale-[1.04]">
                {/* Its label names the bag, in the same link: said once. */}
                <TopPicture photo={top.photo} alt="" />
              </div>
            </div>
          </ViewTransition>
          <SewnLabel small={home.newestBag}>
            <LocalText value={card.name} locale={locale} />
          </SewnLabel>
        </Link>
      ) : (
        <div className="relative">
          <div className={frame}>{top ? <TopPicture photo={top.photo} alt={home.topPhoto} /> : <NoPhoto />}</div>
          <SewnLabel small={home.labelKind}>
            <span translate="no">{words.meta.brand}</span>
          </SewnLabel>
        </div>
      )}
    </section>
  );
}

const frame = 'relative aspect-[4/5] overflow-hidden rounded-panel bg-tint shadow-float';

function TopPicture({ photo, alt }: { photo: TopPhoto['photo']; alt: string }) {
  return (
    <BagPhoto
      photo={photo}
      sizes={sizesIn(topFrame, photo)}
      alt={alt}
      eager
      className="absolute inset-0 size-full object-cover"
    />
  );
}

/**
 * The cream label with its line of gold stitches, sewn over the photo's edge as the workshop's is on its bags,
 * once in the store (docs/design/store.md, "Its rules").
 */
function SewnLabel({ small, children }: { small: string; children: React.ReactNode }) {
  return (
    <p className="absolute start-4 bottom-4 grid max-w-60 gap-[0.1rem] rounded-thumb border border-hair bg-canvas px-5 py-[0.85rem] shadow-lift before:absolute before:inset-[5px] before:rounded-[0.3rem] before:border before:border-dashed before:border-gold/65 before:content-[''] wide:-start-6 wide:bottom-6">
      <span className="text-xs text-muted">{small} </span>
      <span className="leading-[1.5] font-semibold break-words transition-colors duration-200 group-hover:text-olive">
        {children}
      </span>
    </p>
  );
}
