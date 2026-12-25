import type { ReactNode } from 'react';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { Notice } from '@yalfan/shared/ui/Notice';
import { t } from '../../shared/i18n/fa';
import { CheckIcon, PlusIcon } from '../../shared/ui/icons';
import { photoAddress } from './photos';
import type { Photo } from './patternsApi';

// What a page shows of its photos and of those on their way (sendPhotos.ts), on a model's page and on the
// store's first page (tasks 11.4i, 11.4h).

/** The frames the store cuts a photo by, so what is cut off there is cut off here. */
const frames = {
  /** A bag's, on its card and its page, and the first page's at its top. */
  tall: 'aspect-[4/5]',
  /** A group's on the first page. */
  wide: 'aspect-[4/3]',
  /** One of the workshop's steps. */
  low: 'aspect-[16/10]',
} as const;

export type PhotoFrame = keyof typeof frames;

/** The dashed tile that takes new photos, chosen from the computer. */
export function AddTile({
  label,
  frame = 'tall',
  children,
}: {
  label: string;
  frame?: PhotoFrame;
  children: ReactNode;
}) {
  return (
    <label
      className={`grid ${frames[frame]} cursor-pointer content-center justify-items-center gap-2 rounded-lg border-2 border-dashed border-line-strong p-2 text-center text-sm text-body hover:border-brand-line hover:bg-subtle has-focus-visible:outline-2 has-focus-visible:outline-offset-2 has-focus-visible:outline-brand`}
    >
      <PlusIcon />
      {label}
      {children}
    </label>
  );
}

export function SendingTile({ name, order }: { name: string; order?: number }) {
  return (
    <li
      style={order === undefined ? undefined : { order }}
      className="grid aspect-[4/5] w-36 animate-pulse place-items-center rounded-lg bg-fill p-2 text-center text-xs text-body"
    >
      <span role="status">
        <span className="sr-only">{name} </span>
        {t('photos.sending')}
      </span>
    </li>
  );
}

/**
 * Whether the photos chosen are in: how many are still on their way, with a word not to close the page, then
 * «ذخیره شد» for a moment. Nothing while there is nothing to say. A screen reader hears each file's own tile
 * while it is sent, and «ذخیره شد» from a region that is always there, since one added with its words is not
 * read; out of the flow, so it takes no room on the strip.
 */
export function SendState({ onTheWay, saved }: { onTheWay: number; saved: boolean }) {
  return (
    <>
      <p role="status" className="sr-only">
        {saved && onTheWay === 0 ? t('photos.saved') : ''}
      </p>
      {onTheWay > 0 ? (
        <p aria-hidden="true" className="text-sm text-body">
          {t('photos.onTheWay', { count: toPersianDigits(String(onTheWay)) })}
        </p>
      ) : saved ? (
        <p aria-hidden="true" className="inline-flex items-center gap-1 text-sm font-medium text-success">
          <CheckIcon />
          {t('photos.saved')}
        </p>
      ) : null}
    </>
  );
}

export function Refusals({ refusals }: { refusals: readonly string[] }) {
  return refusals.map((refusal, index) => (
    <Notice key={index} tone="danger">
      {refusal}
    </Notice>
  ));
}

/** A photo in the frame the store gives it, asked for at `width`: twice the room it takes, for a sharp screen. */
export function Picture({
  photo,
  alt,
  frame = 'tall',
  width = 288,
}: {
  photo: Photo;
  alt: string;
  frame?: PhotoFrame;
  width?: number;
}) {
  return (
    <picture>
      <source type="image/avif" srcSet={photoAddress(photo, width, 'avif')} />
      <img
        src={photoAddress(photo, width, 'jpg')}
        alt={alt}
        loading="lazy"
        draggable={false}
        className={`${frames[frame]} w-full rounded-lg bg-fill object-cover`}
      />
    </picture>
  );
}
