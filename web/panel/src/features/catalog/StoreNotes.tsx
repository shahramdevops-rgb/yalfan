import { useQueryClient } from '@tanstack/react-query';
import { useId, useRef, useState, type FormEvent, type KeyboardEvent, type RefObject } from 'react';
import { fieldCode, toProblem } from '@yalfan/shared/api/problem';
import { Button } from '@yalfan/shared/ui/Button';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { Notice } from '@yalfan/shared/ui/Notice';
import { refusalMessage } from '../../shared/api/refusal';
import type { Write } from '../../shared/api/serialWrites';
import { errorMessage, t } from '../../shared/i18n/fa';
import { InsetForm } from '../../shared/ui/Form';
import { TextAreaField } from '../../shared/ui/TextAreaField';
import {
  storePageApi,
  storePageKey,
  type StoreNoteKind,
  type StoreNotesDetails,
  type StorePageDetails,
} from './storePageApi';
import { languageNames, languages, writtenIn } from './translations';

/** In the order they stand on a bag's page. */
const kinds = ['care', 'delivery', 'returns'] as const satisfies readonly StoreNoteKind[];

/** Every language a text is written in, the Persian first: the one the store falls back on. */
const written = ['fa', ...languages] as const;
type WrittenIn = (typeof written)[number];

/** The longest text the API takes (StoreNote.TextMaxLength). */
const textMaxLength = 1000;

interface StoreNotesProps {
  notes: StoreNotesDetails;
  write: Write<StorePageDetails>;
}

/**
 * The workshop's texts on every bag's page, washing, delivery and returns (task 11.5e, ADR 0095): each written once
 * for all the bags, shown here as the store has it and opened by a tap. One not written is not in the store, and
 * says so.
 */
export function StoreNotes({ notes, write }: StoreNotesProps) {
  const headingId = useId();
  return (
    <Card labelledBy={headingId}>
      <CardHeader id={headingId} title={t('storeNotes.title')} hint={t('storeNotes.hint')} />
      <div className="flex flex-col gap-3">
        {kinds.map((kind) => (
          <Note key={kind} kind={kind} notes={notes} write={write} />
        ))}
      </div>
    </Card>
  );
}

interface NoteProps extends StoreNotesProps {
  kind: StoreNoteKind;
}

function Note({ kind, notes, write }: NoteProps) {
  const [open, setOpen] = useState(false);
  const line = useRef<HTMLButtonElement>(null);
  const note = notes[kind];
  const name = t(`storeNotes.${kind}`);
  const named = (some: readonly (typeof languages)[number][]) =>
    some.map((language) => t(languageNames[language])).join(t('storeNotes.and'));
  const others = languages.filter((language) => note[language] !== null);
  const missing = languages.filter((language) => note[language] === null);

  return (
    <div className="flex flex-col gap-3">
      <button
        ref={line}
        type="button"
        onClick={() => setOpen(true)}
        title={t('storeNotes.change', { note: name })}
        aria-expanded={open}
        className="-mx-2 flex flex-col gap-0.5 rounded-md px-2 py-1.5 text-start hover:bg-fill focus-visible:outline-2 focus-visible:outline-brand"
      >
        <span className="font-bold text-ink">{name}</span>
        {!open &&
          (note.fa === null ? (
            <span className="text-muted">
              {others.length > 0 ? t('storeNotes.noPersian', { languages: named(others) }) : t('storeNotes.none')}
            </span>
          ) : (
            <>
              <span className="break-words whitespace-pre-line text-body">{note.fa}</span>
              {/* Said only while something is missing: a text whole in its three languages needs no word about them. */}
              {missing.length > 0 && (
                <span className="text-sm text-muted">{t('storeNotes.missing', { languages: named(missing) })}</span>
              )}
            </>
          ))}
      </button>
      {open && <NoteForm kind={kind} notes={notes} write={write} line={line} onClose={() => setOpen(false)} />}
    </div>
  );
}

interface NoteFormProps extends NoteProps {
  /** The line that opened it, which gets the focus back when the form closes. */
  line: RefObject<HTMLButtonElement | null>;
  onClose: () => void;
}

/** The text in its three languages; one emptied is taken off, and one not touched is not sent. */
function NoteForm({ kind, notes, write, line, onClose }: NoteFormProps) {
  const queryClient = useQueryClient();
  const headingId = useId();
  // As it was when the form opened: what is sent is what was changed from it, so another's text saved meanwhile in a
  // language not touched here stays.
  const [saved] = useState(() => {
    const note = notes[kind];
    return { fa: note.fa ?? '', ar: note.ar ?? '', en: note.en ?? '' };
  });
  const [typed, setTyped] = useState<Record<WrittenIn, string>>(saved);
  const [errors, setErrors] = useState<Partial<Record<WrittenIn, string>>>({});
  const [refused, setRefused] = useState<string>();
  const [busy, setBusy] = useState(false);

  async function save(event: FormEvent) {
    event.preventDefault();
    setRefused(undefined);
    setErrors({});

    const changed = (language: WrittenIn) => (typed[language].trim() === saved[language] ? null : typed[language]);
    const body = { fa: changed('fa'), ar: changed('ar'), en: changed('en') };
    if (written.every((language) => body[language] === null)) {
      onClose();
      return;
    }

    setBusy(true);
    try {
      await write(() => storePageApi.write(kind, body));
      onClose();
    } catch (error) {
      const problem = toProblem(error);
      if (problem.code === 'catalog.store_note_changed') {
        // Read before anything can be pressed, so the line has the other's text once this closes; what was typed
        // stays, to be saved again or not.
        await queryClient.invalidateQueries({ queryKey: storePageKey });
      }
      setBusy(false);
      const boxes = written.flatMap((language) => {
        const code = fieldCode(problem, language);
        return code ? [[language, errorMessage(code)] as const] : [];
      });
      setErrors(Object.fromEntries(boxes));
      if (boxes.length === 0) {
        setRefused(refusalMessage(error));
      }
    }
  }

  function onKeyDown(event: KeyboardEvent<HTMLFormElement>) {
    if (event.key === 'Escape' && !busy) {
      event.preventDefault();
      onClose();
    }
  }

  return (
    <InsetForm labelledBy={headingId} onSubmit={save} onKeyDown={onKeyDown} returnFocus={line}>
      <h3 id={headingId} className="font-bold">
        {t('storeNotes.change', { note: t(`storeNotes.${kind}`) })}
      </h3>
      <p className="-mt-2 text-sm text-muted">{t('storeNotes.formHint')}</p>

      {written.map((language) => (
        <TextAreaField
          key={language}
          label={t(language === 'fa' ? 'language.fa' : languageNames[language])}
          rows={5}
          autoFocus={language === 'fa'}
          maxLength={textMaxLength}
          value={typed[language]}
          onChange={(event) => {
            const text = event.target.value;
            setTyped((before) => ({ ...before, [language]: text }));
            setErrors((before) => ({ ...before, [language]: undefined }));
          }}
          error={errors[language]}
          disabled={busy}
          {...(language === 'fa' ? {} : writtenIn(language))}
        />
      ))}

      {refused && <Notice tone="danger">{refused}</Notice>}

      <div className="flex flex-wrap gap-3">
        <Button type="submit" busy={busy}>
          {t('translations.form.save')}
        </Button>
        <Button variant="secondary" onClick={onClose} disabled={busy}>
          {t('translations.form.cancel')}
        </Button>
      </div>
    </InsetForm>
  );
}
