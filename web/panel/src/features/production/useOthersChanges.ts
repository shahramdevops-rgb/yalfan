import { useState } from 'react';

/**
 * Whether the record on the page was changed by someone else while it was open (Q.13): it came
 * with a revision the page's own saves did not raise, or a save was refused for it. The page then
 * says so beside the record as it is now, because what was being typed was typed from the old one.
 * `saved` takes the revision each of the page's own saves answered, before the record is kept.
 */
export function useOthersChanges(revision: number) {
  const [seen, setSeen] = useState(revision);
  const [own, setOwn] = useState(revision);
  const [changed, setChanged] = useState(false);

  // Adjusted while drawing, so the sentence is there with the first drawing of the new record.
  if (seen !== revision) {
    setSeen(revision);
    if (revision !== own) {
      setChanged(true);
    }
  }

  return {
    changed,
    refused: () => setChanged(true),
    saved: (next: number) => {
      setOwn(next);
      setChanged(false);
    },
  };
}
