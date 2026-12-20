// The two looks of a way on, for a link or a button alike, as drawn (`.lnk` and `.btn` in
// docs/design/prototypes/store.html). On the element itself, since a button, unlike a link, takes no
// underline from around it. In a file of their own, since a component's file exports only components
// (fast refresh).

/** The words and the gold line under them. */
export const textLink =
  'inline-block cursor-pointer underline decoration-gold decoration-1 underline-offset-[0.45em] transition-colors duration-300 ease-store hover:text-olive hover:decoration-olive';

/** The words in a hairline frame that fills under the pointer: the one way on from where it stands. */
export const boxLink =
  'inline-flex min-h-12 cursor-pointer items-center justify-center rounded-[2px] border border-current px-[1.6rem] transition-colors duration-500 ease-store hover:border-ink hover:bg-ink hover:text-canvas';
