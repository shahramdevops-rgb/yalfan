'use client';

import {
  useEffect,
  useEffectEvent,
  useLayoutEffect,
  useRef,
  useState,
  type KeyboardEvent,
  type PointerEvent,
} from 'react';
import { RoundButton } from '../shell/RoundButton';
import { fallbackOf, pageSizes, photoUrl, srcSetOf, type StorePhoto } from './photos';
import {
  closer,
  closest,
  fitIn,
  fitted,
  held,
  landing,
  pinched,
  scaledAt,
  underPointer,
  type Point,
  type Size,
  type View,
} from './zoomView';

/** The zoom's words, in the page's language. */
export interface ZoomWords {
  /** Its own name: the bag's photos. */
  name: string;
  close: string;
  /** The button that takes the photo closer and back. */
  zoom: string;
  previous: string;
  next: string;
}

interface ZoomProps {
  photos: readonly StorePhoto[];
  /** Each photo's words for one who cannot see it, by its place: the gallery's. */
  alts: readonly string[];
  /** Which photo it is, «عکس ۲ از ۳», by its place: the gallery's. */
  labels: readonly string[];
  words: ZoomWords;
  /** The photo it opens on. */
  start: number;
  /** It was closed, with this photo in view. */
  onClose: (place: number) => void;
}

/** The room kept above and below a whole photo for the close button and the bar (zoomView.ts, `fitIn`). */
const margin = 80;

/** How far a finger or a mouse moves before a press is no longer a tap. */
const slop = 8;

/** How far a swipe goes against the first or the last photo, for each pixel the finger moves. */
const against = 0.3;

/** How much of the screen an arrow key moves a photo that is closer. */
const keyStep = 0.15;

/** Which way each arrow key moves a photo that is closer: the left one shows more of its left side. */
const keyMoves: Partial<Record<string, Point>> = {
  ArrowLeft: { x: 1, y: 0 },
  ArrowRight: { x: -1, y: 0 },
  ArrowUp: { x: 0, y: 1 },
  ArrowDown: { x: 0, y: -1 },
};

/** Where the next photo lies on the screen: to the right in English, to the left in Persian and Arabic. */
function forwardOf(element: HTMLElement | null): 1 | -1 {
  return element && getComputedStyle(element).direction === 'rtl' ? -1 : 1;
}

/**
 * What a press on the photo is doing: one finger or the mouse, which may still turn out to be a tap; or two
 * fingers, a pinch, with where they started.
 */
type Gesture =
  | { kind: 'press'; id: number; mouse: boolean; start: Point; time: number; view: View; moved: boolean }
  | { kind: 'pinch'; from: { distance: number; middle: Point }; view: View };

/**
 * A bag's zoom (task 11.4c), as drawn in 11.0b: its photos on the whole screen, in the browser's own modal
 * <dialog> (ADR 0030), so the keyboard stays inside it, Esc and a phone's Back close it, and the page under
 * it does not scroll. Mounted only when it opens, so nothing of it is in the page, or asked for, before.
 *
 * - A click or a tap takes the photo 2.5 times closer, and again back to whole. Closer, the photo follows
 *   the mouse, and a finger drags it; two fingers, or a trackpad's pinch, take it up to four times.
 * - The arrow keys go to the next photo or the one before (the next is to the left in Persian and Arabic);
 *   closer, they move the photo. A finger swipes from one photo to the next.
 * - Each photo is shown with the file the page has already downloaded; its largest file is asked for only
 *   once it is taken closer, and covers it when it has come.
 *
 * Every gesture is the script's own (`touch-action: none`): the browser's own pinch would take the whole
 * page closer, buttons and all, and its own swipe cannot hand over to a pinch halfway.
 */
export function Zoom({ photos, alts, labels, words, start, onClose }: ZoomProps) {
  const dialog = useRef<HTMLDialogElement>(null);
  const closeButton = useRef<HTMLButtonElement>(null);
  const stage = useRef<HTMLDivElement>(null);
  const track = useRef<HTMLDivElement>(null);
  /** Each photo's frame that moves and grows, by its place, while it is drawn. */
  const frames = useRef(new Map<number, HTMLDivElement>());
  const [place, setPlace] = useState(start);
  const [screen, setScreen] = useState<Size | null>(null);
  const [zoomed, setZoomed] = useState(false);
  // The photos drawn: the one in view and those beside it, for a swipe to show; never fewer again.
  const [near, setNear] = useState<ReadonlySet<number>>(() => new Set([start - 1, start, start + 1]));
  // The photos whose largest file is asked for: those taken closer.
  const [sharp, setSharp] = useState<ReadonlySet<number>>(() => new Set());
  const view = useRef<View>(fitted);
  const fingers = useRef(new Map<number, Point>());
  const gesture = useRef<Gesture | null>(null);
  const count = photos.length;
  const several = count > 1;
  const photo = photos[place];
  const fit = screen && photo ? fitIn(screen, photo, margin) : null;

  // Open as soon as it is mounted, the focus on its close button, as drawn.
  useLayoutEffect(() => {
    const element = dialog.current;
    if (element && !element.open) {
      element.showModal();
    }
    closeButton.current?.focus();
  }, []);

  // Whether the strip has stood on a photo yet: it moves there at once the first time, and glides after.
  const placed = useRef(false);

  // The screen's size, now and whenever it changes. Turned, its width changes: the photo is whole again,
  // since where it stood was measured across the other way, and the strip jumps to it rather than gliding
  // from where the photo stood on the old width.
  useLayoutEffect(() => {
    const element = stage.current;
    if (!element) {
      return;
    }
    let width = 0;
    const watch = new ResizeObserver(([entry]) => {
      if (!entry) {
        return;
      }
      if (entry.contentRect.width !== width) {
        width = entry.contentRect.width;
        placed.current = false;
        view.current = fitted;
        for (const frame of frames.current.values()) {
          frame.style.transform = '';
        }
        setZoomed(false);
      }
      setScreen({ width: entry.contentRect.width, height: entry.contentRect.height });
    });
    watch.observe(element);
    return () => watch.disconnect();
  }, []);

  const forward = () => forwardOf(track.current);

  /** The strip of photos on the one in view, moved `drag` pixels by a finger on its way to another. */
  const placeTrack = (drag: number, animate: boolean) => {
    const element = track.current;
    if (!element || !screen) {
      return;
    }
    element.style.transition = animate ? '' : 'none';
    element.style.transform = `translateX(${-forward() * place * screen.width + drag}px)`;
  };

  // On the photo in view: at once when it opens or the screen turns, gliding from one photo to the next.
  useLayoutEffect(() => {
    if (!screen || !track.current) {
      return;
    }
    track.current.style.transition = placed.current ? '' : 'none';
    track.current.style.transform = `translateX(${-forwardOf(track.current) * place * screen.width}px)`;
    placed.current = true;
  }, [place, screen]);

  /** The photo in view moved and grown to `next`; gliding there after a tap or a key, with the finger. */
  const apply = (next: View, animate: boolean) => {
    view.current = next;
    const element = frames.current.get(place);
    if (element) {
      element.style.transition = animate ? '' : 'none';
      element.style.transform = `translate(${next.x}px, ${next.y}px) scale(${next.scale})`;
    }
  };

  /** Taken closer: its largest file asked for, and the button saying so. */
  const cameCloser = () => {
    setZoomed(true);
    setSharp((now) => (now.has(place) ? now : new Set(now).add(place)));
  };

  const toWhole = () => {
    apply(fitted, true);
    setZoomed(false);
  };

  const go = (to: number) => {
    const next = Math.min(Math.max(to, 0), count - 1);
    if (next === place) {
      placeTrack(0, true);
      return;
    }
    // The photo left behind is whole again when it comes back.
    apply(fitted, true);
    setZoomed(false);
    setPlace(next);
    setNear((now) => new Set([...now, next - 1, next, next + 1]));
  };

  /**
   * A point on the screen, from its centre. The zoom fills the screen from its corner, so this and `across`
   * work from the size measured, and a mouse's every move does not ask the browser for the layout again.
   */
  const fromCentre = (on: Size, x: number, y: number): Point => ({ x: x - on.width / 2, y: y - on.height / 2 });

  /** Where a mouse is on the screen, from 0 to 1 across and down. */
  const across = (on: Size, event: { clientX: number; clientY: number }): Point => ({
    x: event.clientX / on.width,
    y: event.clientY / on.height,
  });

  /** Two fingers: how far apart, and the point between them. */
  const spread = () => {
    const [one, two] = [...fingers.current.values()];
    if (!one || !two || !screen) {
      return null;
    }
    return {
      distance: Math.max(1, Math.hypot(one.x - two.x, one.y - two.y)),
      middle: fromCentre(screen, (one.x + two.x) / 2, (one.y + two.y) / 2),
    };
  };

  /** A tap or a click: closer where it was, or whole again. */
  const tap = (event: PointerEvent<HTMLDivElement>) => {
    if (!fit || !screen) {
      return;
    }
    if (view.current.scale > 1) {
      toWhole();
      return;
    }
    cameCloser();
    const { x, y } = fromCentre(screen, event.clientX, event.clientY);
    apply(
      event.pointerType === 'mouse'
        ? underPointer(closer, across(screen, event), fit, screen)
        : scaledAt(fitted, closer, { x, y }, fit, screen),
      true,
    );
  };

  const onPointerDown = (event: PointerEvent<HTMLDivElement>) => {
    if (event.pointerType === 'mouse' && event.button !== 0) {
      return;
    }
    event.currentTarget.setPointerCapture(event.pointerId);
    fingers.current.set(event.pointerId, { x: event.clientX, y: event.clientY });
    if (fingers.current.size === 1) {
      gesture.current = {
        kind: 'press',
        id: event.pointerId,
        mouse: event.pointerType === 'mouse',
        start: { x: event.clientX, y: event.clientY },
        time: event.timeStamp,
        view: view.current,
        moved: false,
      };
      return;
    }
    const from = spread();
    if (fingers.current.size === 2 && from) {
      // A swipe begun with the first finger gives way to the pinch.
      placeTrack(0, true);
      gesture.current = { kind: 'pinch', from, view: view.current };
    }
  };

  const onPointerMove = (event: PointerEvent<HTMLDivElement>) => {
    if (!fit || !screen) {
      return;
    }
    // A mouse moves the photo it is over, pressed or not: a press of it is only ever a click.
    if (event.pointerType === 'mouse') {
      if (view.current.scale > 1) {
        apply(underPointer(view.current.scale, across(screen, event), fit, screen), true);
      }
      return;
    }
    if (!fingers.current.has(event.pointerId)) {
      return;
    }
    fingers.current.set(event.pointerId, { x: event.clientX, y: event.clientY });
    const now = gesture.current;
    if (now?.kind === 'pinch') {
      const to = spread();
      if (to) {
        const was = view.current.scale;
        const next = pinched(now.view, now.from, to, fit, screen);
        apply(next, false);
        // Its largest file once the fingers have really taken it closer, not for two that only touched.
        if (was === 1 && next.scale > 1) {
          cameCloser();
        }
      }
      return;
    }
    if (now?.kind !== 'press' || now.id !== event.pointerId) {
      return;
    }
    const dx = event.clientX - now.start.x;
    const dy = event.clientY - now.start.y;
    if (!now.moved && Math.hypot(dx, dy) < slop) {
      return;
    }
    now.moved = true;
    if (now.view.scale > 1) {
      apply(held({ scale: now.view.scale, x: now.view.x + dx, y: now.view.y + dy }, fit, screen), false);
    } else if (several) {
      const toward = -forward() * dx;
      const pastAnEnd = (place === 0 && toward < 0) || (place === count - 1 && toward > 0);
      placeTrack(pastAnEnd ? dx * against : dx, false);
    }
  };

  const onPointerUp = (event: PointerEvent<HTMLDivElement>) => {
    const now = gesture.current;
    fingers.current.delete(event.pointerId);
    if (now?.kind === 'pinch') {
      // Pinched back to nearly whole: whole, before a finger left on the screen takes it from there.
      if (view.current.scale < 1.1) {
        toWhole();
      }
      // One finger left on the screen goes on moving the photo; none, and the pinch is over.
      const [left] = [...fingers.current.entries()];
      gesture.current = left
        ? {
            kind: 'press',
            id: left[0],
            mouse: false,
            start: left[1],
            time: event.timeStamp,
            view: view.current,
            moved: true,
          }
        : null;
      return;
    }
    if (now?.kind !== 'press' || now.id !== event.pointerId) {
      return;
    }
    gesture.current = null;
    const dx = event.clientX - now.start.x;
    const dy = event.clientY - now.start.y;
    if (!now.moved && Math.hypot(dx, dy) < slop) {
      if (event.type === 'pointerup') {
        tap(event);
      }
      return;
    }
    if (now.view.scale === 1 && !now.mouse && several && screen) {
      const toward = -forward() * dx;
      const speed = toward / Math.max(1, event.timeStamp - now.time);
      go(landing(place, count, toward, speed, screen.width));
    }
  };

  // A trackpad's pinch, which the browser sends as the wheel with Ctrl held, as is Ctrl with a mouse's
  // wheel: the photo closer or farther, never the page, over the buttons too. A listener of the browser's
  // own, since React's cannot stop the browser's zoom.
  const onWheel = useEffectEvent((event: WheelEvent) => {
    if (!event.ctrlKey || !fit || !screen) {
      return;
    }
    event.preventDefault();
    const scale = Math.min(Math.max(view.current.scale * Math.exp(-event.deltaY / 100), 1), closest);
    if (scale > 1) {
      cameCloser();
      apply(underPointer(scale, across(screen, event), fit, screen), false);
    } else if (view.current.scale > 1) {
      toWhole();
    }
  });
  useEffect(() => {
    const element = dialog.current;
    if (!element) {
      return;
    }
    const listener = (event: WheelEvent) => onWheel(event);
    element.addEventListener('wheel', listener, { passive: false });
    return () => element.removeEventListener('wheel', listener);
  }, []);

  const onKeyDown = (event: KeyboardEvent<HTMLDialogElement>) => {
    const move = keyMoves[event.key];
    if (event.altKey || event.ctrlKey || event.metaKey || !move) {
      return;
    }
    event.preventDefault();
    const now = view.current;
    if (now.scale > 1) {
      if (fit && screen) {
        const step = keyStep * Math.min(screen.width, screen.height);
        apply(held({ scale: now.scale, x: now.x + move.x * step, y: now.y + move.y * step }, fit, screen), true);
      }
    } else if (move.x !== 0) {
      // The arrow toward the next photo, the left one in Persian and Arabic; not held back until the screen
      // is measured, so a key pressed the moment it opens is not lost.
      const ahead = forward() === 1 ? 'ArrowRight' : 'ArrowLeft';
      go(place + (event.key === ahead ? 1 : -1));
    }
  };

  const toggle = () => {
    if (!fit || !screen) {
      return;
    }
    if (view.current.scale > 1) {
      toWhole();
    } else {
      cameCloser();
      apply(scaledAt(fitted, closer, { x: 0, y: 0 }, fit, screen), true);
    }
  };

  return (
    <dialog
      ref={dialog}
      aria-label={words.name}
      onClose={() => onClose(place)}
      onKeyDown={onKeyDown}
      className="m-0 size-full max-h-none max-w-none overflow-hidden bg-canvas text-ink backdrop:bg-canvas open:animate-zoom-open"
    >
      <div
        ref={stage}
        onPointerDown={onPointerDown}
        onPointerMove={onPointerMove}
        onPointerUp={onPointerUp}
        onPointerCancel={onPointerUp}
        className={`absolute inset-0 touch-none overflow-hidden select-none ${zoomed ? 'cursor-zoom-out' : 'cursor-zoom-in'}`}
      >
        <div ref={track} className="flex h-full transition-transform duration-500 ease-store">
          {photos.map((each, at) => {
            const size = screen && fitIn(screen, each, margin);
            const largest = Math.max(...each.widths);
            return (
              <div
                key={each.id}
                aria-hidden={at === place ? undefined : true}
                className="relative h-full w-full flex-none overflow-hidden"
              >
                {size && near.has(at) && (
                  <div
                    ref={(element) => {
                      if (element) {
                        frames.current.set(at, element);
                      }
                      return () => {
                        frames.current.delete(at);
                      };
                    }}
                    style={{ width: size.width, height: size.height }}
                    className="absolute inset-0 m-auto transition-transform duration-500 ease-store"
                  >
                    {/* The file the page has already downloaded, by the gallery's own sizes, so it opens at once. */}
                    <picture>
                      <source type="image/avif" srcSet={srcSetOf(each, 'avif')} sizes={pageSizes} />
                      <img
                        src={fallbackOf(each)}
                        srcSet={srcSetOf(each, 'jpg')}
                        sizes={pageSizes}
                        width={each.width}
                        height={each.height}
                        alt={alts[at] ?? ''}
                        draggable={false}
                        decoding="async"
                        className="absolute inset-0 size-full"
                      />
                    </picture>
                    {/* Its largest file over it once it is taken closer, shown when it has come. */}
                    {sharp.has(at) && (
                      <picture>
                        <source type="image/avif" srcSet={photoUrl(each, largest, 'avif')} />
                        <img
                          src={photoUrl(each, largest, 'jpg')}
                          width={each.width}
                          height={each.height}
                          alt=""
                          draggable={false}
                          decoding="async"
                          onLoad={(event) => {
                            event.currentTarget.dataset.come = '';
                          }}
                          className="absolute inset-0 size-full opacity-0 transition-opacity duration-300 ease-store data-come:opacity-100"
                        />
                      </picture>
                    )}
                  </div>
                )}
              </div>
            );
          })}
        </div>
      </div>
      <RoundButton
        ref={closeButton}
        icon="close"
        label={words.close}
        onClick={() => dialog.current?.close()}
        className="absolute end-3 top-[max(0.75rem,env(safe-area-inset-top))] bg-canvas/90"
      />
      <div className="pointer-events-none absolute inset-x-0 bottom-[max(1rem,env(safe-area-inset-bottom))] flex justify-center px-4">
        <div className="pointer-events-auto flex items-center gap-1 rounded-full border border-hair bg-canvas/90 p-1">
          {several && (
            <RoundButton
              icon="previous"
              label={words.previous}
              aria-disabled={place === 0 || undefined}
              onClick={() => go(place - 1)}
              className="aria-disabled:cursor-default aria-disabled:opacity-35 aria-disabled:hover:bg-transparent"
            />
          )}
          {several && (
            <p aria-live="polite" className="min-w-[5.5rem] text-center text-caption text-muted">
              {labels[place]}
            </p>
          )}
          {several && (
            <RoundButton
              icon="next"
              label={words.next}
              aria-disabled={place === count - 1 || undefined}
              onClick={() => go(place + 1)}
              className="aria-disabled:cursor-default aria-disabled:opacity-35 aria-disabled:hover:bg-transparent"
            />
          )}
          <RoundButton
            icon={zoomed ? 'zoomOut' : 'zoomIn'}
            label={words.zoom}
            aria-pressed={zoomed}
            onClick={toggle}
            className="aria-pressed:bg-accent! aria-pressed:text-on-accent!"
          />
        </div>
      </div>
    </dialog>
  );
}
