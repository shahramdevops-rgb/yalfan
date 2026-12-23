'use client';

import { useCallback, useEffect, useRef, useState, ViewTransition, type ReactNode } from 'react';
import { flushSync } from 'react-dom';
import { Icon } from '../shell/Icon';
import { BagPhoto, ClothPhoto } from './BagPhoto';
import { NoPhoto } from './NoPhoto';
import { pageSizes, type StorePhoto } from './photos';
import { growsWhenOpened, type CardsOn } from './transitions';
import { Zoom, type ZoomWords } from './Zoom';

interface GalleryProps {
  /** The bag's photos in the workshop's order, the first its main one: one at least (ADR 0070). */
  photos: readonly StorePhoto[];
  /** Each photo's words for one who cannot see it, by its place. */
  alts: readonly string[];
  /** Each small photo's name, «عکس ۲ از ۳», by its place. */
  labels: readonly string[];
  /** The group of small photos, for a screen reader. */
  label: string;
  /**
   * The names the bag's cards give its photo on the first page and on the list (transitions.ts), so the
   * card's photo grows into this one when the card is opened.
   */
  names: Record<CardsOn, string>;
  /** The zoom's words, and the name of each large photo that opens it, by its place. */
  zoom: { words: ZoomWords; opens: readonly string[] };
}

/**
 * A bag's photos (task 11.4f), as drawn in the second look: one large in its 4:5 frame, the others beside
 * it in one strip, swiped by a finger and snapped to each; under it on a computer the small photos, which
 * bring theirs into the frame, and on a phone a dot for each, so the name and the choices are still in the
 * first screen. The swipe is CSS's; the script keeps the small photos and the dots on the one in view, and
 * moves the strip when a small one is chosen. A bag of one photo has neither row: nothing to choose. The
 * photo in view opens the zoom (task 11.4c, Zoom.tsx), which is in the page only while it is open.
 *
 * What a phone downloads: the first photo at once, the next once the page has loaded, and then always the
 * one after the photo in view, so a swipe never meets an empty frame and a bag of twelve photos does not
 * cost twelve. Not the browser's lazy loading alone: it counts a strip's next photos as near the screen
 * and asks for them all at once. Those not yet asked for are in the page but not drawn, so a search engine
 * still finds them; with no script the first one alone is seen.
 */
export function Gallery({ photos, alts, labels, label, names, zoom }: GalleryProps) {
  const strip = useRef<HTMLDivElement>(null);
  const [shown, setShown] = useState(0);
  // How many of the photos, from the first, are drawn and so asked for: as many as the page's load, a swipe,
  // the pointer or a choice has reached. Never fewer again, so a photo seen once stays.
  const [drawn, setDrawn] = useState(1);
  const several = photos.length > 1;
  const reach = useCallback((place: number) => setDrawn((now) => Math.max(now, place + 1)), []);

  // The second once the first has come, so it never competes with it: after the page's load, which waits
  // for the first, when the page is opened; after the first photo's own when a card opened it, the page
  // having loaded long before.
  useEffect(() => {
    const first = strip.current?.querySelector('img');
    if (!several || !first) {
      return;
    }
    const next = () => reach(1);
    if (document.readyState !== 'complete') {
      window.addEventListener('load', next, { once: true });
      return () => window.removeEventListener('load', next);
    }
    if (first.complete) {
      const soon = setTimeout(next);
      return () => clearTimeout(soon);
    }
    // A photo that fails is no reason to hold the next one back.
    first.addEventListener('load', next, { once: true });
    first.addEventListener('error', next, { once: true });
    return () => {
      first.removeEventListener('load', next);
      first.removeEventListener('error', next);
    };
  }, [several, reach]);

  // Where a chosen small photo sends the strip, while it is on its way: the photos it passes are not the
  // one shown, so neither the small photos nor a screen reader step through them. Let go when it arrives,
  // or a moment later if a finger stopped it first.
  const heading = useRef<number | null>(null);
  const letGo = useRef<ReturnType<typeof setTimeout>>(undefined);
  useEffect(() => () => clearTimeout(letGo.current), []);

  // The photo in view, from how far the strip has scrolled: each photo is the strip's whole width, and a
  // right-to-left strip scrolls to negative numbers, so by its size alone. The one after it is drawn as
  // soon as one comes into view.
  const onScroll = useCallback(() => {
    const element = strip.current;
    if (!element || element.clientWidth === 0) {
      return;
    }
    const place = Math.round(Math.abs(element.scrollLeft) / element.clientWidth);
    reach(place + 1);
    if (heading.current !== null && place !== heading.current) {
      return;
    }
    heading.current = null;
    setShown(place);
  }, [reach]);

  const show = (place: number, at = false) => {
    const element = strip.current;
    if (!element) {
      return;
    }
    // The photos up to the one chosen are drawn before the strip moves, so it has somewhere to go.
    flushSync(() => reach(place));
    const backwards = getComputedStyle(element).direction === 'rtl' ? -1 : 1;
    const still = at || matchMedia('(prefers-reduced-motion: reduce)').matches;
    heading.current = place;
    clearTimeout(letGo.current);
    letGo.current = setTimeout(() => {
      heading.current = null;
    }, 1000);
    element.scrollTo({ left: backwards * place * element.clientWidth, behavior: still ? 'instant' : 'smooth' });
    setShown(place);
  };

  // The photo the zoom (task 11.4c) is open on, while it is open.
  const [zooming, setZooming] = useState<number | null>(null);
  // Closed on another photo, the strip is on that one at once, and the focus on it, as it was on the one
  // that opened the zoom: the browser's own return of the focus would scroll the strip back to that one.
  const closeZoom = (place: number) => {
    setZooming(null);
    show(place, true);
    strip.current?.querySelector<HTMLButtonElement>(`[data-zoom="${place}"]`)?.focus({ preventScroll: true });
  };

  return (
    <div className="grid gap-4">
      {/* To the screen's own edges on a phone, as drawn; a large photo's corners and its soft shadow from a
          computer. Answering to both cards' names, one around the other in the same box: only the one whose
          card was on the page before takes part, so the other has no name then (transitions.ts). */}
      <ViewTransition name={names.home} {...growsWhenOpened}>
        <div className="-mx-(--pad) wide:mx-0 wide:rounded-panel wide:shadow-lift">
          <ViewTransition name={names.list} {...growsWhenOpened}>
            {/* Out of the keyboard's way: the small photos are its way through them. */}
            <div
              ref={strip}
              tabIndex={-1}
              onScroll={several ? onScroll : undefined}
              className="flex aspect-[4/5] snap-x snap-mandatory [scrollbar-width:none] overflow-x-auto overflow-y-hidden overscroll-x-contain bg-tint wide:rounded-panel"
            >
              {/* Never without one (ADR 0070), but a page from before its photos were taken off stays whole. */}
              {photos.length === 0 && (
                <div className="relative h-full w-full flex-none">
                  <NoPhoto />
                </div>
              )}
              {photos.map((photo, place) => (
                <div
                  key={photo.id}
                  className={`relative h-full w-full flex-none snap-start snap-always ${place < drawn ? '' : 'hidden'}`}
                >
                  <BagPhoto
                    photo={photo}
                    sizes={pageSizes}
                    alt={alts[place] ?? ''}
                    eager={place === 0}
                    className="block size-full object-cover"
                  />
                  {/* Over the photo, not around it, so the photo keeps its own words for a screen reader.
                      Only the one in view is a stop of the keyboard: a focus on another would scroll the
                      strip to it. On a phone's width, and on a wide screen no pointer hovers over (a touch tablet),
                      where no cursor shows, a magnifier says the photo opens. */}
                  <button
                    type="button"
                    data-zoom={place}
                    aria-label={zoom.opens[place] ?? ''}
                    aria-haspopup="dialog"
                    tabIndex={place === shown ? 0 : -1}
                    onClick={() => setZooming(place)}
                    className="absolute inset-0 cursor-zoom-in focus-visible:outline-offset-[-0.375rem]"
                  >
                    <span className="absolute end-3 bottom-3 grid size-9 place-items-center rounded-full border border-hair bg-canvas/85 text-ink wide:hidden [@media(hover:none)]:grid">
                      <Icon name="zoomIn" className="size-5" />
                    </span>
                  </button>
                </div>
              ))}
            </div>
          </ViewTransition>
        </div>
      </ViewTransition>
      {several && (
        <div
          role="group"
          aria-label={label}
          className="-mt-2 flex justify-center wide:mt-0 wide:grid wide:grid-cols-6 wide:gap-3"
        >
          {photos.map((photo, place) => (
            <Small
              key={photo.id}
              chosen={place === shown}
              label={labels[place] ?? ''}
              onChoose={() => show(place)}
              onNear={() => reach(place)}
            >
              <ClothPhoto photo={photo} className="block size-full object-cover" />
            </Small>
          ))}
        </div>
      )}
      {zooming !== null && (
        <Zoom photos={photos} alts={alts} labels={labels} words={zoom.words} start={zooming} onClose={closeZoom} />
      )}
    </div>
  );
}

interface SmallProps {
  chosen: boolean;
  label: string;
  onChoose: () => void;
  /** Under the pointer or the keyboard's focus: its large photo is asked for before it is chosen. */
  onNear: () => void;
  children: ReactNode;
}

/**
 * One photo to bring into the frame. On a computer its small photo, as drawn: the one in the frame whole and
 * edged in olive, the others a little faded. On a phone a dot, olive for the one in view, in a target wide
 * enough for a finger, longer than the others: a way to the photos besides the swipe, for a hand that cannot swipe and for the
 * keyboard. The small photo is not downloaded there, since it is not shown.
 */
function Small({ chosen, label, onChoose, onNear, children }: SmallProps) {
  return (
    <button
      type="button"
      aria-label={label}
      aria-current={chosen ? 'true' : undefined}
      onClick={onChoose}
      onPointerEnter={onNear}
      onFocus={onNear}
      className={`grid size-6 cursor-pointer place-items-center rounded-full wide:block wide:aspect-square wide:size-auto wide:overflow-hidden wide:rounded-thumb wide:border-2 wide:bg-tint wide:p-0.5 wide:transition-[opacity,border-color] wide:duration-300 wide:ease-store ${chosen ? 'wide:border-olive' : 'wide:border-transparent wide:opacity-70 wide:hover:opacity-100'}`}
    >
      {/* The one in view longer and in olive, the others in the muted ink: told apart by more than colour,
          and each seen on the cream at more than 3 to 1. */}
      <span
        className={`size-[0.4rem] rounded-full transition-[scale,background-color] duration-300 ease-store wide:hidden ${chosen ? 'scale-x-[2.4] bg-olive' : 'bg-muted'}`}
      />
      <span className="hidden size-full overflow-hidden rounded-[0.3rem] wide:block">{children}</span>
    </button>
  );
}
