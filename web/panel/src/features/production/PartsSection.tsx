import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useId, useState, type FormEvent } from 'react';
import { fieldCode, toProblem } from '@yalfan/shared/api/problem';
import { attempt, refusalMessage } from '../../shared/api/refusal';
import { useSerialWrites, type Write } from '../../shared/api/serialWrites';
import { errorMessage, t } from '../../shared/i18n/fa';
import { Button } from '@yalfan/shared/ui/Button';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { Chip } from '../../shared/ui/Chip';
import { Field } from '../../shared/ui/Form';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { NameList } from '../../shared/ui/NameList';
import { Notice } from '@yalfan/shared/ui/Notice';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { moveItem } from '../../shared/ui/sortable';
import { partsApi, partsKey, type Part, type PartPlace } from './partsApi';
import { PartRate } from './PartRate';
import { useRates, type Rates } from './useRates';
import { defaultStage, sideOf, withSide } from './parts';
import { stagesApi, stagesKey, type Stage } from './stagesApi';

/** Sends one change of the model's parts, in turn with the card's other changes (ADR 0025). */
type PartsWrite = Write<Part[]>;

const ignore = () => undefined;

const outdated = 'production.part_order_outdated';

/** The longest part name the API takes (ProductPart.NameMaxLength). */
const nameMaxLength = 50;

const places: readonly PartPlace[] = ['outside', 'inside'];

/**
 * A model's own parts (ADR 0033), in two groups: those given to a contractor, each with its kind
 * of work and its piece rate, and those done inside the workshop, which take no rate. A part is renamed where it stands, dragged within
 * its own group and switched off, never deleted, as every list (ADR 0022). Its side is chosen when
 * it is added and never changes (decided 1405/09/08). Every answer is the whole list, so each
 * change is sent after the one before it and the card shows the list as saved.
 */
export function PartsSection({ productId, productIsActive }: { productId: string; productIsActive: boolean }) {
  const headingId = useId();
  const queryClient = useQueryClient();
  const key = partsKey(productId);
  const parts = useQuery({ queryKey: key, queryFn: () => partsApi.list(productId) });
  const stages = useQuery({ queryKey: stagesKey, queryFn: stagesApi.list });
  const rates = useRates(productId);
  const write: PartsWrite = useSerialWrites<Part[]>(key);
  const [moving, setMoving] = useState(false);
  const [moveError, setMoveError] = useState<string>();

  // Shown in the new order at once; put back if the API refuses it (as the sizes, ADR 0023).
  async function move(side: PartPlace, from: number, to: number) {
    await queryClient.cancelQueries({ queryKey: key });
    const before = queryClient.getQueryData<Part[]>(key);
    if (!before) {
      return;
    }

    const after = withSide(before, side, moveItem(sideOf(before, side), from, to));
    queryClient.setQueryData(key, after);
    setMoving(true);
    setMoveError(undefined);

    try {
      await write(() =>
        partsApi.reorder(
          productId,
          after.map((part) => part.id),
        ),
      );
    } catch (error) {
      queryClient.setQueryData(key, before);
      setMoveError(refusalMessage(error, 'partIds'));

      // Another user changed the parts meanwhile: bring them again, to be dragged again.
      const problem = toProblem(error);
      if ((fieldCode(problem, 'partIds') ?? problem.code) === outdated) {
        void queryClient.invalidateQueries({ queryKey: key });
      }
    } finally {
      setMoving(false);
    }
  }

  const loadError = parts.error ?? stages.error ?? rates.error;
  const shared = rates.rates;

  return (
    <Card labelledBy={headingId}>
      <CardHeader id={headingId} title={t('parts.title')} hint={t('parts.hint')} />

      {(parts.isPending || stages.isPending || rates.isPending) && !loadError && <ListSkeleton rows={3} />}
      {loadError && (
        <LoadError
          error={loadError}
          onRetry={() => {
            void parts.refetch();
            void stages.refetch();
            rates.refetch();
          }}
        />
      )}

      {parts.data && stages.data && shared && (
        <>
          {places.map((side) => (
            <Side
              key={side}
              side={side}
              productId={productId}
              parts={sideOf(parts.data, side)}
              stages={stages.data}
              rates={shared}
              productIsActive={productIsActive}
              write={write}
              moving={moving}
              onMove={(from, to) => void move(side, from, to)}
            />
          ))}

          {moveError && <Notice tone="danger">{moveError}</Notice>}

          {productIsActive ? (
            <AddPartForm productId={productId} parts={parts.data} stages={stages.data} write={write} />
          ) : (
            <p className="text-sm text-muted">{t('parts.inactiveNoAdd')}</p>
          )}
        </>
      )}
    </Card>
  );
}

interface SideProps {
  side: PartPlace;
  productId: string;
  /** This side's parts, in their order. */
  parts: Part[];
  stages: Stage[];
  rates: Rates;
  productIsActive: boolean;
  write: PartsWrite;
  moving: boolean;
  onMove: (from: number, to: number) => void;
}

/** One group of parts: its title, what it means, and its list; an outside part has its kind of work and its rate. */
function Side({ side, productId, parts, stages, rates, productIsActive, write, moving, onMove }: SideProps) {
  const headingId = useId();
  const outside = side === 'outside';

  return (
    <section aria-labelledby={headingId} className="flex flex-col gap-2">
      <div>
        <h3 id={headingId} className="font-bold">
          {t(outside ? 'parts.outside' : 'parts.inside')}
        </h3>
        <p className="text-sm text-muted">{t(outside ? 'parts.outsideHint' : 'parts.insideHint')}</p>
      </div>
      <NameList
        items={parts}
        onRename={(partId, name) =>
          attempt(() => write(() => partsApi.rename(productId, partId, name)), ignore, 'name')
        }
        onSetActive={(partId, isActive) =>
          attempt(() => write(() => partsApi.setActive(productId, partId, isActive)), ignore)
        }
        onMove={parts.length > 1 ? onMove : undefined}
        moving={moving}
        emptyText={t(outside ? 'parts.noOutside' : 'parts.noInside')}
        renderDetail={
          outside
            ? (part) => (
                <PartRate
                  productId={productId}
                  part={part}
                  rates={rates}
                  canAdd={productIsActive && part.isActive}
                  lead={<StageSelect productId={productId} part={part} stages={stages} write={write} />}
                />
              )
            : undefined
        }
      />
    </section>
  );
}

/**
 * The kind of work of an outside part, changed by picking another. Only active stages are
 * offered; the part's own stays shown, marked, when it was deactivated since (ADR 0022).
 */
function StageSelect({
  productId,
  part,
  stages,
  write,
}: {
  productId: string;
  part: Part;
  stages: Stage[];
  write: PartsWrite;
}) {
  const id = useId();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string>();
  const current = part.stage;
  const offered = stages.filter((stage) => stage.isActive || stage.id === current?.id);

  async function change(stageId: string) {
    setBusy(true);
    setError(await attempt(() => write(() => partsApi.changeStage(productId, part.id, stageId)), ignore));
    setBusy(false);
  }

  return (
    <div className="flex flex-col gap-1">
      <div className="flex items-center gap-2">
        <label htmlFor={id} className="text-sm text-muted">
          {t('parts.stage')}
          <span className="sr-only">{t('parts.stageOf', { name: part.name })}</span>
        </label>
        <select
          id={id}
          value={current?.id ?? ''}
          onChange={(event) => void change(event.target.value)}
          disabled={busy}
          className="h-9 rounded-lg border border-line-strong bg-surface px-2 text-sm outline-none focus:border-brand-line focus:ring-2 focus:ring-brand-glow disabled:opacity-60"
        >
          {offered.map((stage) => (
            <option key={stage.id} value={stage.id}>
              {stage.isActive ? stage.name : t('parts.inactiveStage', { name: stage.name })}
            </option>
          ))}
        </select>
      </div>
      {error && <FieldError>{error}</FieldError>}
    </div>
  );
}

interface AddPartFormProps {
  productId: string;
  parts: Part[];
  stages: Stage[];
  write: PartsWrite;
}

/**
 * A new part: outside or inside, for an outside part its kind of work, then its name, which Enter
 * adds. As `AddNameForm`, the name empties as soon as it is sent, so the next can be typed at
 * once, and a refused name comes back with its message. The side and the kind of work stay as
 * they were, so the parts of one kind are added one after another; outside comes first, because
 * the three inside parts a model starts with are already there.
 */
function AddPartForm({ productId, parts, stages, write }: AddPartFormProps) {
  const headingId = useId();
  const nameId = useId();
  const stageId = useId();
  const [name, setName] = useState('');
  const [place, setPlace] = useState<PartPlace>('outside');
  const [chosenStage, setChosenStage] = useState<string>();
  const [error, setError] = useState<string>();
  const [stageError, setStageError] = useState<string>();
  const [sending, setSending] = useState(0);

  const active = stages.filter((stage) => stage.isActive);
  const stage = chosenStage ?? defaultStage(parts, active);

  async function submit(event: FormEvent) {
    event.preventDefault();
    const sent = name;
    if (sent.trim() === '') {
      return;
    }

    if (place === 'outside' && !stage) {
      setStageError(errorMessage('production.part_stage_required'));
      return;
    }

    setName('');
    setError(undefined);
    setStageError(undefined);
    setSending((count) => count + 1);
    const refused = await attempt(
      () =>
        write(() =>
          partsApi.add(productId, { name: sent, place, stageId: place === 'outside' ? (stage ?? null) : null }),
        ),
      ignore,
      'name',
    );
    setSending((count) => count - 1);

    if (refused) {
      setError(refused);
      setName((typed) => (typed === '' ? sent : typed));
    }
  }

  return (
    <form
      onSubmit={(event) => void submit(event)}
      noValidate
      aria-labelledby={headingId}
      className="flex flex-col gap-4 border-t border-line-soft pt-5"
    >
      <h3 id={headingId} className="font-bold">
        {t('parts.add')}
      </h3>

      <Field label={t('parts.place')} hint={t('parts.addHint')}>
        <div className="flex flex-wrap items-center gap-2">
          {places.map((choice) => (
            <Chip
              key={choice}
              label={t(choice === 'outside' ? 'parts.outside' : 'parts.inside')}
              on={place === choice}
              onToggle={() => {
                setPlace(choice);
                setStageError(undefined);
              }}
            />
          ))}
        </div>
      </Field>

      {place === 'outside' && (
        <div className="flex flex-col gap-1.5">
          <label htmlFor={stageId} className="text-sm font-medium text-label">
            {t('parts.stage')}
          </label>
          {active.length === 0 ? (
            <p className="text-sm text-warning">{t('parts.noStages')}</p>
          ) : (
            <select
              id={stageId}
              value={stage ?? ''}
              onChange={(event) => {
                setChosenStage(event.target.value);
                setStageError(undefined);
              }}
              aria-invalid={stageError ? true : undefined}
              className={`h-12 rounded-lg border bg-surface px-3 text-base outline-none focus:border-brand-line focus:ring-2 focus:ring-brand-glow sm:max-w-xs ${
                stageError ? 'border-danger-line' : 'border-line-strong'
              }`}
            >
              {!stage && (
                <option value="" disabled>
                  {t('parts.chooseStage')}
                </option>
              )}
              {active.map((option) => (
                <option key={option.id} value={option.id}>
                  {option.name}
                </option>
              ))}
            </select>
          )}
          {stageError && <FieldError>{stageError}</FieldError>}
        </div>
      )}

      <div className="flex flex-col gap-1.5">
        <div className="flex items-center gap-3">
          <label htmlFor={nameId} className="text-sm font-medium text-label">
            {t('parts.name')}
          </label>
          {sending > 0 && (
            <span className="flex items-center gap-1.5 text-xs text-muted" role="status">
              <span
                className="size-3 animate-spin rounded-full border-2 border-current border-e-transparent"
                aria-hidden
              />
              {t('list.sending')}
            </span>
          )}
        </div>
        <div className="flex gap-2">
          <input
            id={nameId}
            value={name}
            onChange={(event) => {
              setName(event.target.value);
              setError(undefined);
            }}
            aria-invalid={error ? true : undefined}
            aria-describedby={error ? `${nameId}-error` : undefined}
            maxLength={nameMaxLength}
            autoComplete="off"
            className={`h-12 min-w-0 flex-1 rounded-lg border bg-surface px-3 text-base outline-none focus:border-brand-line focus:ring-2 focus:ring-brand-glow sm:max-w-sm ${
              error ? 'border-danger-line' : 'border-line-strong'
            }`}
          />
          <Button type="submit" disabled={name.trim() === ''}>
            {t('list.add')}
          </Button>
        </div>
        {error && <FieldError id={`${nameId}-error`}>{error}</FieldError>}
      </div>
    </form>
  );
}
