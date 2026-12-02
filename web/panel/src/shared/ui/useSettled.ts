import { useEffect, useState } from 'react';

/** How long typing must pause before a list is searched, as for a list's search box. */
const typingPause = 300;

/**
 * The text once typing has paused, so a slow line is not sent every letter: a `SearchPicker`
 * searching on the server (a model on a new order, a contractor given work).
 */
export function useSettled(text: string): string {
  const [settled, setSettled] = useState(text);
  useEffect(() => {
    const timer = setTimeout(() => setSettled(text), typingPause);
    return () => clearTimeout(timer);
  }, [text]);
  return settled;
}
