import { useEffect, useRef, useState, type DragEvent } from 'react';
import { attempt } from '../../shared/api/refusal';
import { errorMessage, t } from '../../shared/i18n/fa';
import { maxPhotoBytes } from './photos';

// Photos sent from the computer, on a model's page and on the store's first page (tasks 11.4i, 11.4h): chosen
// or dropped, sent one by one, each saved as it arrives. What is drawn of it is PhotoParts.tsx.

/** A photo dropped beside its place would otherwise open in the browser, in place of the panel. */
export function useFilesKeptOff() {
  useEffect(() => {
    const keepThePage = (event: globalThis.DragEvent) => {
      if (event.dataTransfer?.types.includes('Files')) {
        event.preventDefault();
      }
    };

    window.addEventListener('dragover', keepThePage);
    window.addEventListener('drop', keepThePage);
    return () => {
      window.removeEventListener('dragover', keepThePage);
      window.removeEventListener('drop', keepThePage);
    };
  }, []);
}

/** A file on its way, shown as a tile until its photo takes the place. */
interface Sending {
  key: number;
  name: string;
}

/** How long «ذخیره شد» stays once the last photo of a choice is in. */
const savedShownMs = 4000;

const ignore = () => undefined;

/**
 * Files sent one by one, each a request of its own (ADR 0067 point 8), so one refused does not take the
 * others with it and is named by its file, and each photo shows as soon as it is ready. Each is saved once its
 * photo shows, with nothing more to press (ADR 0071, the developer's «ذخیره» asked for in 11.4i): while some
 * are on their way the page says so and the browser asks before it is closed or reloaded, which would lose
 * them; once they are all in, «ذخیره شد» says it for a moment.
 */
export function useSending() {
  const nextKey = useRef(0);
  const onTheWay = useRef(0);
  const anyKept = useRef(false);
  const [sending, setSending] = useState<Sending[]>([]);
  const [refusals, setRefusals] = useState<string[]>([]);
  const [saved, setSaved] = useState(false);
  const busy = sending.length > 0;

  useEffect(() => {
    if (!busy) {
      return;
    }

    const stay = (event: BeforeUnloadEvent) => event.preventDefault();
    window.addEventListener('beforeunload', stay);
    return () => window.removeEventListener('beforeunload', stay);
  }, [busy]);

  useEffect(() => {
    if (!saved) {
      return;
    }

    const timer = window.setTimeout(() => setSaved(false), savedShownMs);
    return () => window.clearTimeout(timer);
  }, [saved]);

  function send(files: readonly File[], sendOne: (file: File) => Promise<unknown>) {
    setRefusals([]);
    setSaved(false);
    for (const file of files) {
      const refuse = (message: string) =>
        setRefusals((current) => [...current, t('photos.refused', { file: file.name, message })]);

      if (file.size > maxPhotoBytes) {
        refuse(errorMessage('catalog.photo_too_large'));
        continue;
      }

      const place = { key: nextKey.current++, name: file.name };
      onTheWay.current++;
      setSending((current) => [...current, place]);
      void attempt(() => sendOne(file), ignore).then((message) => {
        onTheWay.current--;
        setSending((current) => current.filter((each) => each.key !== place.key));
        if (message) {
          refuse(message);
        } else {
          anyKept.current = true;
        }

        if (onTheWay.current === 0 && anyKept.current) {
          anyKept.current = false;
          setSaved(true);
        }
      });
    }
  }

  return { sending, refusals, setRefusals, saved, send };
}

/** Whether something dragged over the page is files from the computer. */
const hasFiles = (event: DragEvent) => event.dataTransfer.types.includes('Files');

/** Where files are dropped from the computer's own folder, lit while they are over it. */
export function useDrop(onFiles: (files: File[]) => void) {
  const [over, setOver] = useState(false);
  return {
    over,
    handlers: {
      onDragOver: (event: DragEvent) => {
        if (hasFiles(event)) {
          event.preventDefault();
          setOver(true);
        }
      },
      onDragLeave: () => setOver(false),
      onDrop: (event: DragEvent) => {
        setOver(false);
        if (hasFiles(event)) {
          event.preventDefault();
          onFiles([...event.dataTransfer.files]);
        }
      },
    },
  };
}

/** A place files are held over. */
export const dropping = 'bg-brand-soft outline-2 outline-offset-4 outline-brand-line';
