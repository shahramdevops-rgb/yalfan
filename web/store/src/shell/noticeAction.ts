/**
 * The way on from a notice (shell/Notice.tsx), a link or a button alike: its words and the gold line
 * under them. On the element itself, since a button, unlike a link, takes no underline from around
 * it. In a file of its own, since a component's file exports only components (fast refresh).
 */
export const noticeAction =
  'inline-block min-h-11 cursor-pointer underline decoration-gold decoration-1 underline-offset-[0.45em] transition-colors duration-300 ease-store hover:text-olive hover:decoration-olive';
