/** The store's few signs, as drawn: thin lines on a grid of 24. */
const paths = {
  menu: 'M4 8.5h16M4 15.5h16',
  close: 'M6 6l12 12M18 6L6 18',
  search: 'M17.5 11a6.5 6.5 0 1 1-13 0 6.5 6.5 0 0 1 13 0M20 20l-4.2-4.2',
};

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
      className={`flex-none fill-none stroke-current stroke-[1.4] ${className}`}
    >
      <path d={paths[name]} strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  );
}
