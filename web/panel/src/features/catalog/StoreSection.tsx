import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useId, useRef, useState, type ChangeEvent, type DragEvent } from 'react';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { Notice } from '@yalfan/shared/ui/Notice';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { attempt, refusalMessage } from '../../shared/api/refusal';
import { useSerialWrites, type Write } from '../../shared/api/serialWrites';
import { errorMessage, t } from '../../shared/i18n/fa';
import { ConfirmDialog } from '../../shared/ui/Dialog';
import { CloseIcon, PlusIcon } from '../../shared/ui/icons';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { moveItem } from '../../shared/ui/sortable';
import { SortableGrid } from '../../shared/ui/SortableGrid';
import { Switch } from '../../shared/ui/Switch';
import { maxPhotoBytes, patternKey, patternsOf, photoAddress, photosOf, photoTypes, type NamedPattern } from './photos';
import { photosApi, photosKey, type Photo } from './photosApi';
import { productsApi, type ProductDetails } from './productsApi';

const ignore = () => undefined;

const digits = (value: number) => toPersianDigits(String(value));

/**
 * What the store shows of a model, put in by the workshop itself (ADR 0067): the switch that puts it
 * there (ADR 0060), and its photos, of each fabric and colour, chosen or dropped, dragged into order,
 * the first being the one on the bag's card.
 */
export function StoreSection({ product, write }: { product: ProductDetails; write: Write<ProductDetails> }) {
  const headingId = useId();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string>();
  const photos = useQuery({ queryKey: photosKey(product.id), queryFn: () => photosApi.list(product.id) });
  // One after another, whichever fabric and colour each is for: every answer is the whole list.
  const writePhotos = useSerialWrites<Photo[]>(photosKey(product.id));

  async function turn(isInStore: boolean) {
    setBusy(true);
    setError(await attempt(() => write(() => productsApi.setInStore(product.id, isInStore)), ignore));
    setBusy(false);
  }

  // A photo dropped beside its place would otherwise open in the browser, in place of the panel.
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

  const patterns = patternsOf(product.variants, photos.data ?? []);

  return (
    <Card labelledBy={headingId}>
      <div className="flex items-start justify-between gap-4">
        <CardHeader id={headingId} title={t('store.title')} hint={t('store.hint')} />
        <div className="flex shrink-0 flex-col items-center gap-1 pt-1">
          <span className="text-xs text-muted">{t('store.shown')}</span>
          <Switch
            checked={product.isInStore}
            onChange={(isInStore) => void turn(isInStore)}
            label={t('store.shownLabel', { name: product.name })}
            disabled={busy}
          />
        </div>
      </div>

      {error && <FieldError>{error}</FieldError>}
      {product.isInStore && !product.isActive && <Notice tone="warning">{t('store.inactiveNote')}</Notice>}

      {photos.isPending ? (
        <ListSkeleton rows={2} />
      ) : photos.isError ? (
        <LoadError error={photos.error} onRetry={() => void photos.refetch()} />
      ) : patterns.length === 0 ? (
        <p className="text-muted">{t('photos.noBags')}</p>
      ) : (
        <ul className="divide-y divide-line-soft">
          {patterns.map((pattern) => (
            <li key={patternKey(pattern)} className="py-5 first:pt-0 last:pb-0">
              <PatternPhotos
                productId={product.id}
                pattern={pattern}
                photos={photosOf(photos.data, pattern)}
                write={writePhotos}
              />
            </li>
          ))}
        </ul>
      )}
    </Card>
  );
}

interface PatternPhotosProps {
  productId: string;
  pattern: NamedPattern;
  photos: Photo[];
  write: Write<Photo[]>;
}

/** A file on its way, shown as a tile until its photo takes the place. */
interface Sending {
  key: number;
  name: string;
}

function PatternPhotos({ productId, pattern, photos, write }: PatternPhotosProps) {
  const queryClient = useQueryClient();
  const headingId = useId();
  const heading = useRef<HTMLHeadingElement>(null);
  const key = photosKey(productId);
  const nextKey = useRef(0);
  const [sending, setSending] = useState<Sending[]>([]);
  const [refusals, setRefusals] = useState<string[]>([]);
  const [moving, setMoving] = useState(false);
  const [removing, setRemoving] = useState<Photo>();
  const [over, setOver] = useState(false);

  const nameOf = (photo: Photo) =>
    t('photos.name', {
      number: digits(photos.findIndex((each) => each.id === photo.id) + 1),
      pattern: pattern.name,
    });

  // Each file is a request of its own, so one refused does not take the others with it, and each
  // photo shows as soon as it is ready.
  function send(files: readonly File[]) {
    setRefusals([]);
    for (const file of files) {
      const refuse = (message: string) =>
        setRefusals((current) => [...current, t('photos.refused', { file: file.name, message })]);

      if (file.size > maxPhotoBytes) {
        refuse(errorMessage('catalog.photo_too_large'));
        continue;
      }

      const place = { key: nextKey.current++, name: file.name };
      setSending((current) => [...current, place]);
      void attempt(() => write(() => photosApi.add(productId, pattern, file)), ignore).then((message) => {
        setSending((current) => current.filter((each) => each.key !== place.key));
        if (message) {
          refuse(message);
        }
      });
    }
  }

  function choose(event: ChangeEvent<HTMLInputElement>) {
    send([...(event.target.files ?? [])]);
    // So the same file can be chosen again, after a refusal or a removal.
    event.target.value = '';
  }

  const takes = (event: DragEvent) => pattern.isActive && event.dataTransfer.types.includes('Files');

  // Shown in the new order at once; the API's own list again if it refuses it.
  async function move(from: number, to: number) {
    await queryClient.cancelQueries({ queryKey: key });
    const order = moveItem(photos, from, to);
    queryClient.setQueryData<Photo[]>(
      key,
      (all) => all && [...all.filter((photo) => patternKey(photo) !== patternKey(pattern)), ...order],
    );
    setMoving(true);
    setRefusals([]);

    try {
      const ids = order.map((photo) => photo.id);
      await write(() => photosApi.reorder(productId, pattern, ids));
    } catch (error) {
      setRefusals([refusalMessage(error, 'photoIds')]);
      await queryClient.invalidateQueries({ queryKey: key });
    } finally {
      setMoving(false);
    }
  }

  async function remove(photo: Photo) {
    setRemoving(undefined);
    setRefusals([]);
    try {
      await write(() => photosApi.remove(productId, photo.id));
      // The button that asked went with its photo.
      heading.current?.focus();
    } catch (error) {
      setRefusals([refusalMessage(error)]);
      // Taken off meanwhile by someone else, perhaps: what the API has is shown.
      await queryClient.invalidateQueries({ queryKey: key });
    }
  }

  return (
    <section
      aria-labelledby={headingId}
      // Files dropped from the computer's own folder, anywhere on the fabric and colour they are of.
      onDragOver={(event) => {
        if (takes(event)) {
          event.preventDefault();
          setOver(true);
        }
      }}
      onDragLeave={() => setOver(false)}
      onDrop={(event) => {
        setOver(false);
        if (takes(event)) {
          event.preventDefault();
          send([...event.dataTransfer.files]);
        }
      }}
      className={`flex flex-col gap-3 rounded-lg ${over ? 'bg-brand-soft outline-2 outline-offset-4 outline-brand-line' : ''}`}
    >
      <div className="flex items-center gap-2">
        <h3
          ref={heading}
          id={headingId}
          tabIndex={-1}
          className={`font-bold outline-none ${pattern.isActive ? '' : 'text-faint'}`}
        >
          {pattern.name}
        </h3>
        {!pattern.isActive && <StatusBadge>{t('list.inactive')}</StatusBadge>}
      </div>

      <SortableGrid
        items={photos}
        getId={(photo) => photo.id}
        getName={nameOf}
        onMove={(from, to) => void move(from, to)}
        locked={moving || sending.length > 0}
        renderItem={(photo, place) => (
          <>
            <Picture photo={photo} alt={nameOf(photo)} />
            {place === 0 && (
              <span className="absolute start-1 top-1">
                <StatusBadge tone="brand">{t('photos.first')}</StatusBadge>
              </span>
            )}
            <button
              type="button"
              aria-label={t('photos.removeLabel', { name: nameOf(photo) })}
              onClick={() => setRemoving(photo)}
              className="absolute end-1 top-1 rounded-md bg-surface p-1.5 text-body shadow-sm ring-1 ring-line hover:bg-danger-soft hover:text-danger-strong focus-visible:outline-2 focus-visible:outline-brand"
            >
              <CloseIcon className="size-4" />
            </button>
          </>
        )}
      >
        {sending.map((file) => (
          <li
            key={file.key}
            style={{ order: photos.length }}
            className="grid aspect-[4/5] w-36 animate-pulse place-items-center rounded-lg bg-fill p-2 text-center text-xs text-body"
          >
            <span role="status">
              <span className="sr-only">{file.name} </span>
              {t('photos.sending')}
            </span>
          </li>
        ))}
        {pattern.isActive && (
          <li style={{ order: photos.length + 1 }} className="relative w-36">
            <label className="grid aspect-[4/5] cursor-pointer content-center justify-items-center gap-2 rounded-lg border-2 border-dashed border-line-strong p-2 text-center text-sm text-body hover:border-brand-line hover:bg-subtle has-focus-visible:outline-2 has-focus-visible:outline-offset-2 has-focus-visible:outline-brand">
              <PlusIcon />
              {t('photos.add')}
              <input
                type="file"
                multiple
                accept={photoTypes}
                onChange={choose}
                aria-label={t('photos.addLabel', { pattern: pattern.name })}
                className="sr-only"
              />
            </label>
          </li>
        )}
      </SortableGrid>

      {refusals.map((refusal, index) => (
        <Notice key={index} tone="danger">
          {refusal}
        </Notice>
      ))}

      {removing && (
        <ConfirmDialog
          title={t('photos.removeTitle')}
          confirmLabel={t('photos.remove')}
          onConfirm={() => void remove(removing)}
          onCancel={() => setRemoving(undefined)}
        >
          <p>{t('photos.removeBody', { pattern: pattern.name })}</p>
          <div className="w-36">
            <Picture photo={removing} alt={nameOf(removing)} />
          </div>
        </ConfirmDialog>
      )}
    </section>
  );
}

/** A photo in the 4:5 frame the store gives it, so what is cut off there is cut off here. */
function Picture({ photo, alt }: { photo: Photo; alt: string }) {
  return (
    <picture>
      <source type="image/avif" srcSet={photoAddress(photo, 288, 'avif')} />
      <img
        src={photoAddress(photo, 288, 'jpg')}
        alt={alt}
        loading="lazy"
        draggable={false}
        className="aspect-[4/5] w-full rounded-lg bg-fill object-cover"
      />
    </picture>
  );
}
