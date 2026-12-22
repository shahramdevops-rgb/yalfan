import { useQuery, useQueryClient } from '@tanstack/react-query';
import {
  useEffect,
  useId,
  useRef,
  useState,
  type ChangeEvent,
  type DragEvent,
  type ReactNode,
  type RefObject,
} from 'react';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { Button } from '@yalfan/shared/ui/Button';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { Notice } from '@yalfan/shared/ui/Notice';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { attempt, refusalMessage } from '../../shared/api/refusal';
import { useSerialWrites, type Write } from '../../shared/api/serialWrites';
import { byPersianName } from '../../shared/format/persianOrder';
import { errorMessage, t } from '../../shared/i18n/fa';
import { AddNameForm } from '../../shared/ui/AddNameForm';
import { Chip } from '../../shared/ui/Chip';
import { ConfirmDialog } from '../../shared/ui/Dialog';
import { CloseIcon, PlusIcon } from '../../shared/ui/icons';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { moveItem } from '../../shared/ui/sortable';
import { SortableGrid } from '../../shared/ui/SortableGrid';
import { Switch } from '../../shared/ui/Switch';
import { catalogListKey, catalogLists, type CatalogListItem } from './catalogListsApi';
import { maxPhotoBytes, newestPattern, patternCode, photoAddress, photoTypes } from './photos';
import { patternsApi, patternsKey, type Pattern, type Photo } from './patternsApi';
import { productsApi, type ProductDetails } from './productsApi';

const ignore = () => undefined;

const digits = (value: number) => toPersianDigits(String(value));

/** A bag of the store as the page heads it, «کیف ۲». */
const nameOf = (pattern: Pick<Pattern, 'number'>) => t('patterns.name', { number: digits(pattern.number) });

/**
 * What the store shows of a model, put in by the workshop itself (ADR 0067): the switch that puts it there
 * (ADR 0060), and its bags (task 11.4i), each made by its photos, chosen or dropped, dragged into order, the
 * first being the one on the bag's card, and said to be of a fabric or of none.
 */
export function StoreSection({ product, write }: { product: ProductDetails; write: Write<ProductDetails> }) {
  const headingId = useId();
  const newBag = useRef<HTMLInputElement>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string>();
  const patterns = useQuery({ queryKey: patternsKey(product.id), queryFn: () => patternsApi.list(product.id) });
  const fabrics = useQuery({ queryKey: catalogListKey('fabrics'), queryFn: catalogLists.fabrics.list });
  // One after another, whichever bag each is for: every answer is the whole list.
  const writePatterns = useSerialWrites<Pattern[]>(patternsKey(product.id));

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

      {patterns.isPending || fabrics.isPending ? (
        <ListSkeleton rows={2} />
      ) : patterns.isError || fabrics.isError ? (
        <LoadError
          error={patterns.error ?? fabrics.error}
          onRetry={() => void Promise.all([patterns.refetch(), fabrics.refetch()])}
        />
      ) : (
        <div className="flex flex-col gap-5">
          {patterns.data.length === 0 ? (
            <p className="text-muted">{t('patterns.none')}</p>
          ) : (
            <ul className="divide-y divide-line-soft">
              {patterns.data.map((pattern) => (
                <li key={pattern.id} className="py-5 first:pt-0 last:pb-0">
                  <PatternStrip
                    product={product}
                    pattern={pattern}
                    fabrics={fabrics.data}
                    write={writePatterns}
                    afterLast={() => newBag.current?.focus()}
                  />
                </li>
              ))}
            </ul>
          )}
          <NewPattern productId={product.id} write={writePatterns} input={newBag} />
        </div>
      )}
    </Card>
  );
}

/** A file on its way, shown as a tile until its photo takes the place. */
interface Sending {
  key: number;
  name: string;
}

/**
 * Files sent one by one, each a request of its own (ADR 0067 point 8), so one refused does not take the
 * others with it and is named by its file, and each photo shows as soon as it is ready.
 */
function useSending() {
  const nextKey = useRef(0);
  const [sending, setSending] = useState<Sending[]>([]);
  const [refusals, setRefusals] = useState<string[]>([]);

  function send(files: readonly File[], sendOne: (file: File) => Promise<unknown>) {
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
      void attempt(() => sendOne(file), ignore).then((message) => {
        setSending((current) => current.filter((each) => each.key !== place.key));
        if (message) {
          refuse(message);
        }
      });
    }
  }

  return { sending, refusals, setRefusals, send };
}

/** Whether something dragged over the page is files from the computer. */
const hasFiles = (event: DragEvent) => event.dataTransfer.types.includes('Files');

/** Where files are dropped from the computer's own folder, lit while they are over it. */
function useDrop(onFiles: (files: File[]) => void) {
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

const dropping = 'bg-brand-soft outline-2 outline-offset-4 outline-brand-line';

/**
 * A new bag, made by its photos: the first file makes it, the others join it, in the order chosen. Chosen
 * or dropped, as on a bag's own strip; no name or form, since the bag is what its photos show.
 */
function NewPattern({
  productId,
  write,
  input,
}: {
  productId: string;
  write: Write<Pattern[]>;
  input: RefObject<HTMLInputElement | null>;
}) {
  const { sending, refusals, send } = useSending();
  const drop = useDrop(sendAll);

  function sendAll(files: File[]) {
    // Filled by the answer that makes the bag; each later file is sent once that one is back (in turn).
    let made: string | undefined;
    send(files, (file) =>
      write(async () => {
        if (made) {
          return patternsApi.add(productId, made, file);
        }
        const answer = await patternsApi.create(productId, file);
        made = newestPattern(answer)?.id;
        return answer;
      }),
    );
  }

  function choose(event: ChangeEvent<HTMLInputElement>) {
    sendAll([...(event.target.files ?? [])]);
    // So the same files can be chosen again, after a refusal.
    event.target.value = '';
  }

  return (
    <div {...drop.handlers} className={`flex flex-col gap-3 rounded-lg ${drop.over ? dropping : ''}`}>
      <ul className="flex flex-wrap gap-3">
        <li className="w-36">
          <AddTile label={t('patterns.new')}>
            <input
              ref={input}
              type="file"
              multiple
              accept={photoTypes}
              onChange={choose}
              aria-label={t('patterns.newLabel')}
              className="sr-only"
            />
          </AddTile>
        </li>
        {sending.map((file) => (
          <SendingTile key={file.key} name={file.name} />
        ))}
      </ul>
      <Refusals refusals={refusals} />
    </div>
  );
}

interface PatternStripProps {
  product: ProductDetails;
  pattern: Pattern;
  fabrics: readonly CatalogListItem[];
  write: Write<Pattern[]>;
  /** Where the focus goes once the bag's last photo is taken off, and the bag with it. */
  afterLast: () => void;
}

function PatternStrip({ product, pattern, fabrics, write, afterLast }: PatternStripProps) {
  const queryClient = useQueryClient();
  const headingId = useId();
  const heading = useRef<HTMLHeadingElement>(null);
  const key = patternsKey(product.id);
  const { sending, refusals, setRefusals, send } = useSending();
  const sendOne = (file: File) => write(() => patternsApi.add(product.id, pattern.id, file));
  const drop = useDrop((files) => send(files, sendOne));
  const [moving, setMoving] = useState(false);
  const [removing, setRemoving] = useState<Photo>();
  const name = nameOf(pattern);
  const { photos } = pattern;

  const photoName = (photo: Photo) =>
    t('photos.name', {
      number: digits(photos.findIndex((each) => each.id === photo.id) + 1),
      pattern: name,
    });

  function choose(event: ChangeEvent<HTMLInputElement>) {
    send([...(event.target.files ?? [])], sendOne);
    // So the same file can be chosen again, after a refusal or a removal.
    event.target.value = '';
  }

  // Shown in the new order at once; the API's own list again if it refuses it.
  async function move(from: number, to: number) {
    await queryClient.cancelQueries({ queryKey: key });
    const order = moveItem(photos, from, to);
    queryClient.setQueryData<Pattern[]>(
      key,
      (all) => all && all.map((each) => (each.id === pattern.id ? { ...each, photos: order } : each)),
    );
    setMoving(true);
    setRefusals([]);

    try {
      const ids = order.map((photo) => photo.id);
      await write(() => patternsApi.reorder(product.id, pattern.id, ids));
    } catch (error) {
      setRefusals([refusalMessage(error, 'photoIds')]);
      await queryClient.invalidateQueries({ queryKey: key });
    } finally {
      setMoving(false);
    }
  }

  async function remove(photo: Photo) {
    const last = photos.length === 1;
    setRemoving(undefined);
    setRefusals([]);
    try {
      await write(() => patternsApi.remove(product.id, photo.id));
      // The button that asked went with its photo; with the last, the whole strip.
      if (last) {
        afterLast();
      } else {
        heading.current?.focus();
      }
    } catch (error) {
      setRefusals([refusalMessage(error)]);
      // Taken off meanwhile by someone else, perhaps: what the API has is shown.
      await queryClient.invalidateQueries({ queryKey: key });
    }
  }

  return (
    <section
      aria-labelledby={headingId}
      // Files dropped from the computer's own folder, anywhere on the bag they are of.
      {...drop.handlers}
      className={`flex flex-col gap-3 rounded-lg ${drop.over ? dropping : ''}`}
    >
      <div className="flex flex-wrap items-baseline gap-x-3 gap-y-1">
        <h3 ref={heading} id={headingId} tabIndex={-1} className="font-bold outline-none">
          {name}
        </h3>
        <span className="text-sm text-muted">
          {t('patterns.code')}{' '}
          {/* Left to right whatever the page: Persian digits around a hyphen would otherwise change places,
              and the code read would not be the one the store shows. */}
          <bdo dir="ltr">{toPersianDigits(patternCode(product.number, pattern.number))}</bdo>
        </span>
      </div>

      <FabricChoice productId={product.id} pattern={pattern} name={name} fabrics={fabrics} write={write} />

      <SortableGrid
        items={photos}
        getId={(photo) => photo.id}
        getName={photoName}
        onMove={(from, to) => void move(from, to)}
        locked={moving || sending.length > 0}
        renderItem={(photo, place) => (
          <>
            <Picture photo={photo} alt={photoName(photo)} />
            {place === 0 && (
              <span className="absolute start-1 top-1">
                <StatusBadge tone="brand">{t('photos.first')}</StatusBadge>
              </span>
            )}
            <button
              type="button"
              aria-label={t('photos.removeLabel', { name: photoName(photo) })}
              onClick={() => setRemoving(photo)}
              className="absolute end-1 top-1 rounded-md bg-surface p-1.5 text-body shadow-sm ring-1 ring-line hover:bg-danger-soft hover:text-danger-strong focus-visible:outline-2 focus-visible:outline-brand"
            >
              <CloseIcon className="size-4" />
            </button>
          </>
        )}
      >
        {sending.map((file) => (
          <SendingTile key={file.key} name={file.name} order={photos.length} />
        ))}
        <li style={{ order: photos.length + 1 }} className="relative w-36">
          <AddTile label={t('photos.add')}>
            <input
              type="file"
              multiple
              accept={photoTypes}
              onChange={choose}
              aria-label={t('photos.addLabel', { pattern: name })}
              className="sr-only"
            />
          </AddTile>
        </li>
      </SortableGrid>

      <Refusals refusals={refusals} />

      {removing && (
        <ConfirmDialog
          title={t('photos.removeTitle')}
          confirmLabel={t('photos.remove')}
          onConfirm={() => void remove(removing)}
          onCancel={() => setRemoving(undefined)}
        >
          <p>{t(photos.length === 1 ? 'photos.removeLastBody' : 'photos.removeBody', { pattern: name })}</p>
          <div className="w-36">
            <Picture photo={removing} alt={photoName(removing)} />
          </div>
        </ConfirmDialog>
      )}
    </section>
  );
}

interface FabricChoiceProps {
  productId: string;
  pattern: Pattern;
  /** The bag's name, «کیف ۲», for the choice's own name. */
  name: string;
  fabrics: readonly CatalogListItem[];
  write: Write<Pattern[]>;
}

/**
 * What the bag is made of, asked as its photos come and left empty if nobody says (the store then says
 * nothing): the fabrics as buttons, one at a time, pressed again to take it off. A fabric not yet on the
 * list is added here, so its name is typed once for every bag (the plan of 11.4i). Switched-off fabrics
 * are left out, unless the bag already has one (ADR 0022).
 */
function FabricChoice({ productId, pattern, name, fabrics, write }: FabricChoiceProps) {
  const queryClient = useQueryClient();
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string>();
  const [adding, setAdding] = useState(false);
  const shown = byPersianName(fabrics.filter((fabric) => fabric.isActive || fabric.id === pattern.fabricId));

  async function choose(fabricId: string | null) {
    setSaving(true);
    setError(await attempt(() => write(() => patternsApi.setFabric(productId, pattern.id, fabricId)), ignore));
    setSaving(false);
  }

  async function added(fabric: CatalogListItem) {
    setAdding(false);
    await queryClient.invalidateQueries({ queryKey: catalogListKey('fabrics') });
    await choose(fabric.id);
  }

  return (
    <div className="flex flex-col gap-2">
      <div role="group" aria-label={t('patterns.fabricLabel', { name })} className="flex flex-wrap items-center gap-2">
        <span aria-hidden="true" className="text-sm font-medium text-label">
          {t('patterns.fabric')}
        </span>
        {shown.map((fabric) => (
          <Chip
            key={fabric.id}
            label={fabric.name}
            on={fabric.id === pattern.fabricId}
            disabled={saving}
            note={fabric.isActive ? undefined : t('bags.inactive')}
            onToggle={() => void choose(fabric.id === pattern.fabricId ? null : fabric.id)}
          />
        ))}
        {!adding && (
          <button
            type="button"
            onClick={() => setAdding(true)}
            className="inline-flex h-10 items-center gap-1.5 rounded-full border border-dashed border-line-strong px-3.5 text-sm text-brand-strong hover:bg-subtle focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-brand"
          >
            <PlusIcon className="size-4" />
            {t('patterns.addFabric')}
          </button>
        )}
      </div>
      {adding && <NewFabric onAdded={(fabric) => void added(fabric)} onCancel={() => setAdding(false)} />}
      {error && <FieldError>{error}</FieldError>}
    </div>
  );
}

/**
 * A fabric's name typed once, added to the list for every bag and chosen for this one: the lists' own
 * field (AddNameForm), opened by its button and closed by Escape or by adding.
 */
function NewFabric({ onAdded, onCancel }: { onAdded: (fabric: CatalogListItem) => void; onCancel: () => void }) {
  const box = useRef<HTMLDivElement>(null);

  // Opened by its own button, to be typed in at once.
  useEffect(() => box.current?.querySelector('input')?.focus(), []);

  return (
    <div
      ref={box}
      onKeyDown={(event) => {
        if (event.key === 'Escape') {
          onCancel();
        }
      }}
      className="flex flex-col items-start gap-1"
    >
      <AddNameForm
        label={t('patterns.newFabricLabel')}
        onAdd={(name) => attempt(() => catalogLists.fabrics.create(name), onAdded)}
      />
      <Button variant="link" onClick={onCancel}>
        {t('dialog.cancel')}
      </Button>
    </div>
  );
}

/** The dashed tile that takes new photos, chosen from the computer. */
function AddTile({ label, children }: { label: string; children: ReactNode }) {
  return (
    <label className="grid aspect-[4/5] cursor-pointer content-center justify-items-center gap-2 rounded-lg border-2 border-dashed border-line-strong p-2 text-center text-sm text-body hover:border-brand-line hover:bg-subtle has-focus-visible:outline-2 has-focus-visible:outline-offset-2 has-focus-visible:outline-brand">
      <PlusIcon />
      {label}
      {children}
    </label>
  );
}

function SendingTile({ name, order }: { name: string; order?: number }) {
  return (
    <li
      style={order === undefined ? undefined : { order }}
      className="grid aspect-[4/5] w-36 animate-pulse place-items-center rounded-lg bg-fill p-2 text-center text-xs text-body"
    >
      <span role="status">
        <span className="sr-only">{name} </span>
        {t('photos.sending')}
      </span>
    </li>
  );
}

function Refusals({ refusals }: { refusals: readonly string[] }) {
  return refusals.map((refusal, index) => (
    <Notice key={index} tone="danger">
      {refusal}
    </Notice>
  ));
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
