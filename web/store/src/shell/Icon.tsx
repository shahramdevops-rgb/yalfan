/** The store's few signs, as drawn: thin lines on a grid of 24. */
const paths = {
  menu: 'M4 8.5h16M4 15.5h16',
  close: 'M6 6l12 12M18 6L6 18',
  search: 'M17.5 11a6.5 6.5 0 1 1-13 0 6.5 6.5 0 0 1 13 0M20 20l-4.2-4.2',
  // A bag's zoom (task 11.4c), as drawn: the magnifier with a plus to come closer and a minus to go back,
  // and the way to the next photo and the one before.
  zoomIn: 'M17.5 11a6.5 6.5 0 1 1-13 0 6.5 6.5 0 0 1 13 0M20 20l-4.2-4.2M8.5 11h5M11 8.5v5',
  zoomOut: 'M17.5 11a6.5 6.5 0 1 1-13 0 6.5 6.5 0 0 1 13 0M20 20l-4.2-4.2M8.5 11h5',
  next: 'M9.5 5.5L16 12l-6.5 6.5',
  previous: 'M14.5 5.5L8 12l6.5 6.5',
  // One of the texts folded under a bag (task 11.5e), as drawn: closed, and open.
  plus: 'M12 5.5v13M5.5 12h13',
  minus: 'M5.5 12h13',
  // The cart (task 11.7b): one of the workshop's own, a tote with its two straps.
  cart: 'M5.2 9h13.6l1 10.5H4.2zM8.8 12V7.2a3.2 3.2 0 0 1 6.4 0V12',
};

/** Signs that point along the line, drawn for left to right: turned over in Persian and Arabic. */
const alongTheLine = new Set<keyof typeof paths>(['next', 'previous']);

interface IconProps {
  name: keyof typeof paths;
  /** Its size, the drawing's unless it stands in a small field. */
  className?: string;
}

/** A sign beside or in place of a button's words, which the button's name says to a screen reader. */
export function Icon({ name, className = 'size-[1.375rem]' }: IconProps) {
  return (
    <svg
      viewBox="0 0 24 24"
      aria-hidden="true"
      className={`flex-none fill-none stroke-current stroke-[1.4] ${alongTheLine.has(name) ? 'rtl:-scale-x-100' : ''} ${className}`}
    >
      <path d={paths[name]} strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  );
}
