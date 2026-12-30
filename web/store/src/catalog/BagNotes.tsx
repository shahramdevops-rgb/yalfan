import type { Messages } from '../i18n/messages';
import { directionOf } from '../i18n/locales';
import { Icon } from '../shell/Icon';
import { postSentence, type StorePost } from '../order/post';
import type { StoreNotes } from './catalog';

interface BagNotesProps {
  notes: StoreNotes;
  /** What the post costs, on the pages that sell. */
  post: StorePost | null;
  words: Messages['notes'];
}

/** As drawn (11.0b): how a bag is looked after, then how it is sent and given back. */
const kinds = ['care', 'delivery', 'returns'] as const;

/**
 * What a buyer asks of any bag before ordering it (task 11.5e, ADR 0095), each the workshop's own text folded under
 * its name: read by the few who ask, so none pushes the page down for the rest. The browser's own `<details>`, which
 * opens with the keyboard and no script, and stays open when another bag or size is chosen. A text not written is
 * not there, and with none there is no part at all. Under the one on delivery the store says itself what the post costs
 * (ADR 0100), on the pages that sell.
 */
export function BagNotes({ notes, post, words }: BagNotesProps) {
  const written = kinds.flatMap((kind) => {
    const note = notes[kind];
    const own = kind === 'delivery' && post ? postSentence(post) : null;
    return note || own ? [{ kind, note, own }] : [];
  });
  if (written.length === 0) {
    return null;
  }
  return (
    <div className="border-b border-hair">
      {written.map(({ kind, note, own }) => (
        <details key={kind} className="group border-t border-hair">
          <summary className="flex cursor-pointer list-none items-center justify-between gap-4 py-3.5 font-medium transition-colors duration-300 ease-store hover:text-olive [&::-webkit-details-marker]:hidden">
            {words[kind]}
            <Icon name="plus" className="size-5 text-muted group-open:hidden" />
            <Icon name="minus" className="hidden size-5 text-muted group-open:block" />
          </summary>
          <div className="grid gap-1 pb-5 text-sm text-pretty text-ink-soft">
            {/* In the lines the workshop typed, and in the language it wrote them in. */}
            {note && (
              <p lang={note.lang} dir={directionOf(note.lang)} className="wrap-break-word whitespace-pre-line">
                {note.text}
              </p>
            )}
            {own && <p>{own}</p>}
          </div>
        </details>
      ))}
    </div>
  );
}
