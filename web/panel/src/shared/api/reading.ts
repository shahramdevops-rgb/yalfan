import { useState } from 'react';

/**
 * Whether a page is still reading its record: nothing is there yet, or what is there was kept from
 * an earlier page and is being read again. For a page whose numbers are acted on (what a contractor
 * brought, a correction of it), which must not be drawn from numbers that have changed since.
 */
export const isReading = (query: { isPending: boolean; isFetching: boolean; isFetchedAfterMount: boolean }) =>
  query.isPending || (query.isFetching && !query.isFetchedAfterMount);

/**
 * Whether a page's read failed and all there is was kept from before it opened: `isReading` ends with the failure, and
 * the old numbers would then pass for what is there now. Asked where the query is, as the page is first drawn. A read
 * that fails later on leaves what this page has read itself, and is not this. `of` names the record read, where one page
 * or form goes from one to another without being drawn anew: each is then judged by what was kept of it.
 */
export function useOnlyKept(query: { isError: boolean; dataUpdatedAt: number }, of = ''): boolean {
  const [opened, setOpened] = useState({ of, at: query.dataUpdatedAt });

  // Adjusted while drawing, so the other record's old numbers are not drawn even once.
  if (opened.of !== of) {
    setOpened({ of, at: query.dataUpdatedAt });
  }

  return query.isError && query.dataUpdatedAt === opened.at;
}
