// The two looks of a way on, for a link or a button alike, as drawn (`.lnk` and `.btn` in
// docs/design/prototypes/store.html). On the element itself, since a button, unlike a link, takes no
// underline from around it. In a file of their own, since a component's file exports only components
// (fast refresh).

/** The words and the gold line under them. */
export const textLink =
  'inline-block cursor-pointer underline decoration-gold decoration-1 underline-offset-[0.45em] transition-colors duration-300 ease-store hover:text-olive hover:decoration-olive';

/**
 * The words in a pill with a hairline edge, the second look's outlined button (`.btn--outline` in
 * docs/design/prototypes/store-look.html): the one way on from where it stands. Its edge turns olive and
 * it takes the tint under the pointer. On the cream only: the band's links are its own.
 */
export const boxLink =
  'inline-flex min-h-12 cursor-pointer items-center justify-center rounded-full border border-hair-strong px-7 font-medium text-ink transition-colors duration-300 ease-store hover:border-olive hover:bg-tint';

/** A step of a page's way back (a list's, a bag's): quiet words that turn olive under the pointer. */
export const crumbLink = 'inline-block py-1 transition-colors duration-300 ease-store hover:text-olive';
