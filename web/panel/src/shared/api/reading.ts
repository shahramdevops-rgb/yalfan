/**
 * Whether a page is still reading its record: nothing is there yet, or what is there was kept from
 * an earlier page and is being read again. For a page whose numbers are acted on (what a contractor
 * brought, a correction of it), which must not be drawn from numbers that have changed since.
 */
export const isReading = (query: { isPending: boolean; isFetching: boolean; isFetchedAfterMount: boolean }) =>
  query.isPending || (query.isFetching && !query.isFetchedAfterMount);
