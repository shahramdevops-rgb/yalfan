'use client';

import { use } from 'react';
import { mainLink } from '../shell/linkStyles';
import { Sending } from './sending';

/** Leaves the order; why it was not left is said under it. */
export function PlaceButton({ name }: { name: string }) {
  const { sending, message } = use(Sending);
  return (
    <div className="grid gap-3">
      <button
        type="submit"
        aria-disabled={sending || undefined}
        className={`${mainLink} w-full ${sending ? 'opacity-60 delay-150' : ''}`}
      >
        {name}
      </button>
      {message && (
        <p role="alert" className="text-sm font-medium text-pretty">
          {message}
        </p>
      )}
    </div>
  );
}
