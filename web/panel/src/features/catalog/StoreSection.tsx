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
import { CheckIcon, CloseIcon, PlusIcon } from '../../shared/ui/icons';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { moveItem } from '../../shared/ui/sortable';
import { SortableGrid } from '../../shared/ui/SortableGrid';
import { Switch } from '../../shared/ui/Switch';
import { catalogListKey, catalogLists, type CatalogListItem } from './catalogListsApi';
import {
  colourFamilies,
  maxPhotoBytes,
  mostColours,
  newestPattern,
  patternCode,
  photoAddress,
  photoTypes,
  tapColour,
  type ColourFamily,
} from './photos';
import { patternsApi, patternsKey, type Pattern, type Photo } from './patternsApi';
import { productsApi, type ProductDetails } from './productsApi';
import { StoreMeasures } from './StoreMeasures';
import { StorePrice } from './StorePrice';
import { StoreTranslations } from './StoreTranslations';

const ignore = () => undefined;

const digits = (value: number) => toPersianDigits(String(value));

/** A bag of the store as the page heads it, «کیف ۲». */
const nameOf = (pattern: Pick<Pattern, 'number'>) => t('patterns.name', { number: digits(pattern.number) });

/**
 * What the store shows of a model, put in by the workshop itself (ADR 0067): the switch that puts it there
 * (ADR 0060), its price (ADR 0079), how large it is (ADR 0081), and its bags (task 11.4i), each made by its photos, chosen or dropped,
 * dragged into order, the first being the one on the bag's card, said to be of a fabric or of none, and its
 * colours put right where the guess of its first photo was wrong (11.4j).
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

      <StorePrice product={product} write={write} />
      <StoreMeasures product={product} write={write} />
      <StoreTranslations product={product} write={write} />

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

/** How long «ذخیره شد» stays once the last photo of a choice is in. */
const savedShownMs = 4000;

/**
 * Files sent one by one, each a request of its own (ADR 0067 point 8), so one refused does not take the
 * others with it and is named by its file, and each photo shows as soon as it is ready. Each is saved once its
 * photo shows, with nothing more to press (ADR 0071, the developer's «ذخیره» asked for in 11.4i): while some
 * are on their way the page says so and the browser asks before it is closed or reloaded, which would lose
 * them; once they are all in, «ذخیره شد» says it for a moment.
 */
function useSending() {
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
  const { sending, refusals, saved, send } = useSending();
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
      <SendState onTheWay={sending.length} saved={saved} />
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
  const { sending, refusals, setRefusals, saved, send } = useSending();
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
      <ColourChoice productId={product.id} pattern={pattern} name={name} write={write} />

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

      <SendState onTheWay={sending.length} saved={saved} />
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
            note={fabric.isActive ? undefined : t('list.inactive')}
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

/** The circles' own colours, written out whole so the build makes each one. */
const swatches: Record<ColourFamily, string> = {
  black: 'bg-swatch-black',
  white: 'bg-swatch-white',
  grey: 'bg-swatch-grey',
  cream: 'bg-swatch-cream',
  brown: 'bg-swatch-brown',
  red: 'bg-swatch-red',
  orange: 'bg-swatch-orange',
  yellow: 'bg-swatch-yellow',
  green: 'bg-swatch-green',
  blue: 'bg-swatch-blue',
  navy: 'bg-swatch-navy',
  pink: 'bg-swatch-pink',
  purple: 'bg-swatch-purple',
};

/** The circles light enough that their tick is drawn in ink; on the others it is white. */
const light: ReadonlySet<ColourFamily> = new Set(['white', 'grey', 'cream', 'orange', 'yellow', 'pink']);

/**
 * The bag's colours, by which a buyer filters and searches the store (task 11.4j, ADR 0071): the thirteen as
 * circles with no word beside them (the developer, 1405/10/02), its own ticked, guessed from its first photo
 * until the operator taps one where the guess is wrong. Each tap is saved at once and shown before the answer,
 * so a second tap reads the first; the API answers what it kept. At most three, as the guess names.
 */
function ColourChoice({
  productId,
  pattern,
  name,
  write,
}: {
  productId: string;
  pattern: Pattern;
  name: string;
  write: Write<Pattern[]>;
}) {
  const queryClient = useQueryClient();
  const hintId = useId();
  const [error, setError] = useState<string>();
  const key = patternsKey(productId);
  const full = pattern.colours.length >= mostColours;

  async function tap(colour: ColourFamily) {
    await queryClient.cancelQueries({ queryKey: key });
    // From the bag as the page has it now, the last tap included, though its answer may not be back.
    const all = queryClient.getQueryData<Pattern[]>(key);
    const current = all?.find((each) => each.id === pattern.id)?.colours ?? pattern.colours;
    const colours = tapColour(current, colour);
    queryClient.setQueryData<Pattern[]>(
      key,
      (patterns) =>
        patterns && patterns.map((each) => (each.id === pattern.id ? { ...each, colours, coloursChosen: true } : each)),
    );
    setError(undefined);

    try {
      await write(() => patternsApi.setColours(productId, pattern.id, colours));
    } catch (refusal) {
      setError(refusalMessage(refusal));
      await queryClient.invalidateQueries({ queryKey: key });
    }
  }

  return (
    <div className="flex flex-col gap-2">
      <div
        role="group"
        aria-label={t('patterns.coloursLabel', { name })}
        aria-describedby={hintId}
        // Closer than the fabrics, as the circles have room of their own around them: a phone then takes the
        // thirteen in two rows, not a third with one.
        className="flex flex-wrap items-center gap-1"
      >
        <span aria-hidden="true" className="me-1 text-sm font-medium text-label">
          {t('patterns.colours')}
        </span>
        {colourFamilies.map((colour) => {
          const on = pattern.colours.includes(colour);
          const word = t(`colourFamily.${colour}`);
          return (
            <button
              key={colour}
              type="button"
              aria-pressed={on}
              aria-label={word}
              title={word}
              disabled={full && !on}
              onClick={() => void tap(colour)}
              className="grid size-10 place-items-center rounded-full focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-brand disabled:cursor-not-allowed disabled:opacity-30"
            >
              <span
                className={`grid size-8 place-items-center rounded-full ring-1 ring-line-strong ring-inset ${swatches[colour]} ${
                  on ? 'outline-2 outline-offset-2 outline-brand' : ''
                }`}
              >
                {on && <CheckIcon className={`size-4 ${light.has(colour) ? 'text-ink' : 'text-on-brand'}`} />}
              </span>
            </button>
          );
        })}
      </div>
      <p id={hintId} className="text-sm text-muted">
        {t(pattern.coloursChosen ? 'patterns.coloursChosen' : 'patterns.coloursGuessed')}
        {full && <> {t('patterns.coloursFull')}</>}
      </p>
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

/**
 * Whether the photos chosen are in: how many are still on their way, with a word not to close the page, then
 * «ذخیره شد» for a moment. Nothing while there is nothing to say. A screen reader hears each file's own tile
 * while it is sent, and «ذخیره شد» from a region that is always there, since one added with its words is not
 * read; out of the flow, so it takes no room on the strip.
 */
function SendState({ onTheWay, saved }: { onTheWay: number; saved: boolean }) {
  return (
    <>
      <p role="status" className="sr-only">
        {saved && onTheWay === 0 ? t('photos.saved') : ''}
      </p>
      {onTheWay > 0 ? (
        <p aria-hidden="true" className="text-sm text-body">
          {t('photos.onTheWay', { count: digits(onTheWay) })}
        </p>
      ) : saved ? (
        <p aria-hidden="true" className="inline-flex items-center gap-1 text-sm font-medium text-success">
          <CheckIcon />
          {t('photos.saved')}
        </p>
      ) : null}
    </>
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
