import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useId, useLayoutEffect, useRef, useState, type ChangeEvent, type RefObject } from 'react';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { refusalMessage } from '../../shared/api/refusal';
import { useSerialWrites, type Write } from '../../shared/api/serialWrites';
import { t } from '../../shared/i18n/fa';
import { ConfirmDialog } from '../../shared/ui/Dialog';
import { focusOnceDrawn } from '../../shared/ui/focusReturn';
import { CloseIcon } from '../../shared/ui/icons';
import { PageHeader } from '../../shared/ui/PageHeader';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { AddTile, Picture, Refusals, SendState, type PhotoFrame } from './PhotoParts';
import type { Photo } from './patternsApi';
import { photoTypes } from './photos';
import { dropping, useDrop, useFilesKeptOff, useSending } from './sendPhotos';
import {
  storePageApi,
  storePageKey,
  type StorePageDetails,
  type StorePageGroup,
  type StorePlace,
} from './storePageApi';
import { PostCharge } from './PostCharge';
import { StoreNotes } from './StoreNotes';

/** The workshop's steps, as the store's first page and its story have them. */
const steps = ['cutting', 'sewing', 'checking'] as const;

/**
 * The store's first page, as the workshop fills it (task 11.4h, ADR 0087): a photo of its own at the top, on
 * each group and beside each of the workshop's steps, each place cut as the store cuts it. An empty place says
 * what the store shows there meanwhile, so none has to be filled. Under them what the post costs a buyer (task
 * 12.2, ADR 0100) and its texts on every bag's page (task 11.5e, ADR 0095). For every role, as the bags' photos are.
 */
export function StoreFrontPage() {
  const page = useQuery({ queryKey: storePageKey, queryFn: storePageApi.read });
  // One after another, whichever place each is for: every answer is the whole page.
  const write = useSerialWrites<StorePageDetails>(storePageKey);
  useFilesKeptOff();

  return (
    <div className="flex max-w-5xl flex-col gap-6">
      <PageHeader title={t('storePage.title')} hint={t('storePage.hint')} />
      {page.isPending ? (
        <Card>
          <ListSkeleton />
        </Card>
      ) : page.isError ? (
        <Card>
          <LoadError error={page.error} onRetry={() => void page.refetch()} />
        </Card>
      ) : (
        <Places page={page.data} write={write} />
      )}
    </div>
  );
}

function Places({ page, write }: { page: StorePageDetails; write: Write<StorePageDetails> }) {
  const [top, groups, workshop] = [useId(), useId(), useId()];
  // The store keeps the three in line: with none it shows words alone, with some a woven ground in the rest.
  const groupsHeading = useRef<HTMLHeadingElement>(null);
  const alone = page.groups.filter((group) => group.isShown).length < 2;
  const stepEmpty = t(steps.some((step) => page[step]) ? 'storePage.stepWoven' : 'storePage.stepEmpty');
  return (
    <>
      <Card labelledBy={top}>
        <CardHeader id={top} title={t('storePage.top')} hint={t('storePage.topHint')} />
        <div className="max-w-60">
          <Place
            at={{ place: 'top' }}
            name={t('storePage.topPlace')}
            photo={page.top}
            frame="tall"
            empty={t('storePage.topEmpty')}
            write={write}
          />
        </div>
      </Card>

      <Card labelledBy={groups}>
        <CardHeader
          id={groups}
          title={t('storePage.groups')}
          hint={t('storePage.groupsHint')}
          heading={groupsHeading}
        />
        {page.groups.length === 0 ? (
          <p className="text-muted">{t('storePage.noGroups')}</p>
        ) : (
          <ul className="grid gap-x-5 gap-y-7 sm:grid-cols-2 lg:grid-cols-3">
            {page.groups.map((group) => (
              <li key={group.categoryId}>
                <Place
                  at={{ place: 'group', categoryId: group.categoryId }}
                  name={group.name}
                  titled
                  inactive={!group.isActive}
                  photo={group.photo}
                  frame="wide"
                  {...saidOf(group, alone)}
                  write={write}
                  goneTo={groupsHeading}
                />
              </li>
            ))}
          </ul>
        )}
      </Card>

      <Card labelledBy={workshop}>
        <CardHeader id={workshop} title={t('storePage.workshop')} hint={t('storePage.workshopHint')} />
        <ul className="grid gap-x-5 gap-y-7 sm:grid-cols-2 lg:grid-cols-3">
          {steps.map((step) => (
            <li key={step}>
              <Place
                at={{ place: step }}
                name={t(`storePage.${step}`)}
                titled
                photo={page[step]}
                frame="low"
                empty={stepEmpty}
                write={write}
              />
            </li>
          ))}
        </ul>
      </Card>

      <PostCharge post={page.post} write={write} />
      <StoreNotes notes={page.notes} write={write} />
    </>
  );
}

/**
 * What is said under a group's place: what the store shows without a photo, or why its first page shows none of
 * it now, an `alone` group being no choice there (ADR 0087 point 11).
 */
function saidOf({ isActive, isShown }: StorePageGroup, alone: boolean): Pick<PlaceProps, 'empty' | 'note'> {
  if (isActive && isShown && !alone) {
    return { empty: t('storePage.groupEmpty') };
  }
  const why = t(!isActive ? 'storePage.groupInactive' : isShown ? 'storePage.groupAlone' : 'storePage.groupNotYet');
  return { empty: why, note: why };
}

interface PlaceProps {
  at: StorePlace;
  /** What the place is for, «کیف دوشی», in its photo's words and its buttons'. */
  name: string;
  /** Whether the name stands over the frame, where several are in one card. */
  titled?: boolean;
  inactive?: boolean;
  photo: Photo | null;
  frame: PhotoFrame;
  /** Under the frame while it is empty: what the store shows there meanwhile. */
  empty: string;
  /** Under a photo the store does not show now: why. */
  note?: string;
  write: Write<StorePageDetails>;
  /** Where the focus goes when the place itself goes with its photo: a group switched off has none without one. */
  goneTo?: RefObject<HTMLElement | null>;
}

/** Twice the frame's width in this page, so the photo is sharp on a phone's screen. */
const pictureWidth = 600;

/**
 * One place: its photo in the store's own frame, or the dashed tile that takes one. The photo itself is pressed
 * to put another in its place, or one is dropped on it from the computer; the cross takes it off, once asked, and
 * so does a drop, which may miss its place: the photo there is deleted for good.
 */
function Place({ at, name, titled = false, inactive = false, photo, frame, empty, note, write, goneTo }: PlaceProps) {
  const queryClient = useQueryClient();
  const input = useRef<HTMLInputElement>(null);
  const { sending, refusals, setRefusals, saved, send } = useSending();
  const [removing, setRemoving] = useState(false);
  const [dropped, setDropped] = useState<File>();
  const removed = useRef(false);
  const busy = sending.length > 0;
  const photoName = t('storePage.photoOf', { place: name });
  const said = photo ? note : empty;

  // What the API has is shown after a refusal: another may have changed the place meanwhile.
  const again = () => queryClient.invalidateQueries({ queryKey: storePageKey });

  function put(files: readonly File[]) {
    if (busy || files.length === 0) {
      return;
    }
    if (files.length > 1) {
      setRefusals([t('storePage.oneEach')]);
      return;
    }
    send(files, (file) =>
      write(() => storePageApi.put(at, photo?.id, file)).catch(async (error: unknown) => {
        await again();
        throw error;
      }),
    );
  }

  const drop = useDrop((files) => {
    if (photo && !busy && files.length === 1) {
      setDropped(files[0]);
    } else {
      put(files);
    }
  });

  function choose(event: ChangeEvent<HTMLInputElement>) {
    put([...(event.target.files ?? [])]);
    // So the same file can be chosen again, after a refusal or a removal.
    event.target.value = '';
  }

  // The cross that asked went with the photo, so the focus goes to the tile now in its place, as it is drawn
  // (ADR 0031 point 2), or where the page says when the place went too.
  useLayoutEffect(() => {
    if (removed.current && !photo) {
      removed.current = false;
      input.current?.focus();
    }
  }, [photo]);
  useLayoutEffect(
    () => () => {
      if (removed.current && goneTo) {
        focusOnceDrawn(goneTo);
      }
    },
    [goneTo],
  );

  async function remove(photoId: string) {
    setRemoving(false);
    setRefusals([]);
    removed.current = true;
    try {
      await write(() => storePageApi.remove(photoId));
    } catch (error) {
      removed.current = false;
      setRefusals([refusalMessage(error)]);
      await again();
    }
  }

  const file = (
    <input
      ref={input}
      type="file"
      accept={photoTypes}
      onChange={choose}
      disabled={busy}
      aria-label={t(photo ? 'storePage.changeLabel' : 'storePage.putLabel', { place: name })}
      className="sr-only"
    />
  );

  return (
    <div className="flex flex-col gap-2">
      {titled && (
        <div className="flex items-center gap-2">
          <h3 className="font-bold break-words">{name}</h3>
          {inactive && <StatusBadge tone="neutral">{t('list.inactive')}</StatusBadge>}
        </div>
      )}
      <div {...drop.handlers} className={`relative rounded-lg ${drop.over ? dropping : ''}`}>
        {photo ? (
          <>
            <label
              className={`group block rounded-lg has-focus-visible:outline-2 has-focus-visible:outline-offset-2 has-focus-visible:outline-brand ${busy ? 'animate-pulse' : 'cursor-pointer'}`}
            >
              <Picture photo={photo} alt={photoName} frame={frame} width={pictureWidth} />
              <span
                aria-hidden="true"
                className="absolute start-2 bottom-2 rounded-md bg-surface px-2.5 py-1 text-sm text-body shadow-sm ring-1 ring-line group-hover:text-brand"
              >
                {busy ? t('photos.sending') : t('storePage.change')}
              </span>
              {file}
            </label>
            {!busy && (
              <button
                type="button"
                aria-label={t('photos.removeLabel', { name: photoName })}
                onClick={() => setRemoving(true)}
                className="absolute end-2 top-2 rounded-md bg-surface p-1.5 text-body shadow-sm ring-1 ring-line hover:bg-danger-soft hover:text-danger-strong focus-visible:outline-2 focus-visible:outline-brand"
              >
                <CloseIcon className="size-4" />
              </button>
            )}
          </>
        ) : (
          <AddTile label={busy ? t('photos.sending') : t('storePage.put')} frame={frame}>
            {file}
          </AddTile>
        )}
      </div>
      {said && <p className="text-sm text-muted">{said}</p>}
      <SendState onTheWay={sending.length} saved={saved} />
      <Refusals refusals={refusals} />

      {dropped && photo && (
        <ConfirmDialog
          title={t('storePage.replaceTitle')}
          confirmLabel={t('storePage.change')}
          onConfirm={() => {
            setDropped(undefined);
            put([dropped]);
          }}
          onCancel={() => setDropped(undefined)}
        >
          <p>{t('storePage.replaceBody', { file: dropped.name })}</p>
          <div className="w-36">
            <Picture photo={photo} alt={photoName} frame={frame} />
          </div>
        </ConfirmDialog>
      )}
      {removing && photo && (
        <ConfirmDialog
          title={t('storePage.removeTitle')}
          confirmLabel={t('photos.remove')}
          onConfirm={() => void remove(photo.id)}
          onCancel={() => setRemoving(false)}
        >
          <p>{t('storePage.removeBody')}</p>
          <div className="w-36">
            <Picture photo={photo} alt={photoName} frame={frame} />
          </div>
        </ConfirmDialog>
      )}
    </div>
  );
}
