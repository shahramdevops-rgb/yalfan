import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query';
import { useId, useLayoutEffect, useRef, useState, type FormEvent, type ReactNode, type RefObject } from 'react';
import { toProblem } from '@yalfan/shared/api/problem';
import { isReading, useOnlyKept } from '../../shared/api/reading';
import { refusalMessage } from '../../shared/api/refusal';
import { dayInTehran, formatWeekdayDay } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { payOf } from '@yalfan/shared/format/money';
import { t } from '../../shared/i18n/fa';
import { Button } from '@yalfan/shared/ui/Button';
import { InsetForm } from '../../shared/ui/Form';
import { TextLink } from '../../shared/ui/Links';
import { Money } from '@yalfan/shared/ui/Money';
import { Notice } from '@yalfan/shared/ui/Notice';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { SearchPicker, type PickerItem } from '../../shared/ui/SearchPicker';
import { TextField } from '@yalfan/shared/ui/TextField';
import { toast } from '../../shared/ui/toasts';
import { useSettled } from '../../shared/ui/useSettled';
import { contractorsOfStageKey, searchContractorsOfStage } from '../parties/partiesApi';
import {
  agreedRate,
  countLength,
  countProblem,
  dueOnOf,
  noRate,
  rateErrors,
  type RateAnswer,
  type RateErrors,
} from './issueSteps';
import { typedDigits } from './orderForm';
import { NoModelRate, RateQuestion } from './RateQuestion';
import type { WorkOrderForms } from './workOrderForms';
import { afterMove, movePart } from './workOrderChanges';
import { issuingKey, issuingsKey, workOrderChanged, workOrdersApi, type WorkOrderDetails } from './workOrdersApi';

const digits = (value: number | string) => toPersianDigits(String(value));

/** What a form that changes the work order says to its page. */
export interface ChangeFormProps {
  workOrder: WorkOrderDetails;
  form: WorkOrderForms;
  /** The line that opened it, which gets the focus back when it closes. */
  line: RefObject<HTMLElement | null>;
  /** Keeps the work order as the save answered it; a move names whom it gave the pieces to. */
  onSaved: (next: WorkOrderDetails, movedTo?: string) => void;
  /** Reads the work order again, after a save refused because it has changed. */
  onStale: () => Promise<void>;
}

interface Errors {
  count?: string;
  contractor?: string;
  rate?: RateErrors;
  days?: string;
  form?: string;
}

/**
 * «انتقال به دیگری» (ADR 0036, as drawn in 2.0): one inset for all of it, how many pieces, to whom, at
 * which rate, and in how many days, because it is one step that takes the pieces back and issues
 * the new work order. The count starts empty, with «همهٔ … تکه», as issuing's does (the drawing filled
 * it in): a count filled in would be sent by an Enter pressed from habit. Only those who do the
 * part's kind of work are offered, without the one who has the pieces, and neither rate is chosen
 * at the start. What stays with the first, which of the rework goes, and what the new work order
 * pays are said before the save, and the button says what it does.
 */
export function MoveForm(props: ChangeFormProps) {
  const { part, productionOrder, product } = props.workOrder;

  if (productionOrder.isClosed) {
    const number = digits(productionOrder.number);
    return (
      <MoveBlocked {...props}>
        <Notice tone="warning">{t('moveWork.orderClosed', { number })}</Notice>
        <TextLink to={`/orders/${productionOrder.id}`}>{t('moveWork.toOrder', { number })}</TextLink>
      </MoveBlocked>
    );
  }

  if (!part.isActive || !part.stage) {
    return (
      <MoveBlocked {...props}>
        <Notice tone="warning">{t('moveWork.partInactive', { part: part.name })}</Notice>
        <TextLink to={`/models/${product.id}`}>{t('issue.toModel')}</TextLink>
      </MoveBlocked>
    );
  }

  return <MoveFields {...props} stage={part.stage} />;
}

function MoveTitle({ id, workOrder }: { id: string; workOrder: WorkOrderDetails }) {
  return (
    <div>
      <h2 id={id} className="font-bold">
        {t('moveWork.title', { number: digits(workOrder.number) })}
      </h2>
      <p className="mt-1 text-sm text-muted">
        {t('moveWork.hint', { out: digits(workOrder.outstanding), name: workOrder.contractor.fullName })}
      </p>
    </div>
  );
}

/** Why nothing of it can be moved now, said before a form is filled in, with where that is changed. */
function MoveBlocked({
  workOrder,
  form,
  line,
  children,
}: Pick<ChangeFormProps, 'workOrder' | 'form' | 'line'> & { children: ReactNode }) {
  const titleId = useId();
  return (
    <InsetForm
      labelledBy={titleId}
      returnFocus={line}
      onSubmit={(event) => {
        event.preventDefault();
        form.close();
      }}
      onKeyDown={(event) => {
        if (event.key === 'Escape') {
          event.preventDefault();
          form.close();
        }
      }}
    >
      <MoveTitle id={titleId} workOrder={workOrder} />
      <div className="flex flex-col items-start gap-2">{children}</div>
      <div className="flex">
        <Button type="submit" variant="secondary" autoFocus>
          {t('rates.form.cancel')}
        </Button>
      </div>
    </InsetForm>
  );
}

function MoveFields({
  workOrder,
  stage,
  form,
  line,
  onSaved,
  onStale,
}: ChangeFormProps & { stage: { id: string; name: string } }) {
  const queryClient = useQueryClient();
  const titleId = useId();
  const today = dayInTehran();
  const { outstanding, reworkOutstanding, part, productionOrder, contractor: him } = workOrder;

  const [count, setCount] = useState('');
  const [query, setQuery] = useState('');
  const [chosen, setChosen] = useState<PickerItem | null>(null);
  const [answer, setAnswer] = useState<RateAnswer>(noRate);
  const [days, setDays] = useState('');
  const [errors, setErrors] = useState<Errors>({});
  const clear = (key: keyof Errors) => setErrors((before) => ({ ...before, [key]: undefined, form: undefined }));

  const search = useSettled(query.trim());
  const contractors = useQuery({
    queryKey: contractorsOfStageKey(search, stage.id),
    queryFn: () => searchContractorsOfStage(search, stage.id),
    placeholderData: keepPreviousData,
  });
  const items: PickerItem[] = (contractors.data?.items ?? [])
    .filter((item) => item.id !== him.id)
    .map((item) => ({
      id: item.id,
      title: item.fullName,
      detail: item.stages.map((each) => each.name).join(t('list.separator')),
    }));

  // The rates are read afresh for each person picked: they are money, and agreed from what is shown.
  const issuing = useQuery({
    queryKey: issuingKey(productionOrder.id, part.id, chosen?.id ?? ''),
    queryFn: () => workOrdersApi.issuing(productionOrder.id, part.id, chosen?.id ?? ''),
    enabled: chosen !== null,
  });
  const onlyKept = useOnlyKept(issuing, chosen?.id);
  const rates = chosen && !isReading(issuing) && !onlyKept ? issuing.data : undefined;
  const modelRate = rates?.modelRate?.amount ?? null;

  // Once the rates of the person picked are drawn, the focus goes on to the question, so the next
  // Enter does not land on «عوض کردن» (ADR 0034 point 17); not when it has gone elsewhere meanwhile.
  const picker = useRef<HTMLDivElement>(null);
  const chips = useRef<HTMLDivElement>(null);
  const focusRate = useRef(false);
  useLayoutEffect(() => {
    if (!focusRate.current || !rates) {
      return;
    }

    focusRate.current = false;
    const active = document.activeElement;
    if (active === null || active === document.body || picker.current?.contains(active)) {
      chips.current?.querySelector('button')?.focus();
    }
  }, [rates]);

  const pieces = Number(count);
  const problem = countProblem(count, outstanding);
  const after = problem === null ? afterMove(workOrder, pieces) : null;
  const rate = agreedRate(answer, modelRate);
  const due = dueOnOf(days, today);

  function pick(item: PickerItem | null) {
    setChosen(item);
    setQuery('');
    // The rate is asked again for whoever is picked (decided 1405/09/08).
    setAnswer(noRate);
    setErrors((before) => ({ count: before.count, days: before.days }));
    focusRate.current = item !== null;
  }

  async function save(event: FormEvent) {
    event.preventDefault();
    const found: Errors = {
      count:
        problem === 'missing'
          ? t('issue.countMissing')
          : problem === 'over'
            ? t('moveWork.over', { out: digits(outstanding), name: him.fullName })
            : undefined,
      contractor: chosen ? undefined : t('moveWork.toMissing'),
      rate: modelRate === null ? undefined : rateErrors(answer, modelRate),
      days: due ? undefined : t('issue.daysMissing'),
    };
    setErrors(found);
    if (problem || !chosen || !due || rate === null || !answer.rateKind) {
      return;
    }

    form.setBusy(true);
    try {
      const next = await workOrdersApi.move(workOrder.id, workOrder.revision, {
        quantity: pieces,
        contractorId: chosen.id,
        dueOn: due,
        rateKind: answer.rateKind,
        rate,
      });
      onSaved(next, chosen.id);
      toast(t('moveWork.done', { count: digits(pieces), name: chosen.title }));
    } catch (error) {
      await refused(error);
    } finally {
      form.setBusy(false);
    }
  }

  async function refused(error: unknown) {
    const { code } = toProblem(error);
    if (code === workOrderChanged) {
      await onStale();
      return;
    }

    // Read again before the refusal is said, which tells him to look at what is there now.
    const at = movePart(code);
    if (at === 'rate' || code === 'production.part_rate_missing') {
      setAnswer(noRate);
      await queryClient.invalidateQueries({ queryKey: issuingsKey });
    } else if (code === 'production.order_closed' || code === 'production.part_inactive') {
      await onStale();
    } else if (at === 'contractor') {
      await contractors.refetch();
    }

    const message = code === 'production.order_changed' ? t('moveWork.orderMoved') : refusalMessage(error);
    setErrors(at === 'rate' ? { rate: { choice: message } } : { [at]: message });
  }

  return (
    <InsetForm
      labelledBy={titleId}
      onSubmit={save}
      returnFocus={line}
      onKeyDown={(event) => {
        // The picker's box takes the first Escape, to empty itself.
        if (event.key === 'Escape' && !event.defaultPrevented && !form.busy) {
          event.preventDefault();
          form.close();
        }
      }}
    >
      <MoveTitle id={titleId} workOrder={workOrder} />
      <div className="flex flex-col items-start gap-1">
        <TextField
          label={t('issue.count')}
          inputMode="numeric"
          autoComplete="off"
          autoFocus
          disabled={form.busy}
          value={toPersianDigits(count)}
          onChange={(event) => {
            setCount(typedDigits(event.target.value, countLength));
            clear('count');
          }}
          hint={
            reworkOutstanding > 0
              ? t('moveWork.countHintRework', { out: digits(outstanding), rework: digits(reworkOutstanding) })
              : t('moveWork.countHint', { out: digits(outstanding) })
          }
          error={errors.count}
          className="sm:w-40"
        />
        <Button
          variant="link"
          disabled={form.busy}
          onClick={() => {
            setCount(String(outstanding));
            clear('count');
          }}
        >
          {t('issue.all', { count: digits(outstanding) })}
        </Button>
      </div>
      <div ref={picker}>
        {contractors.isError ? (
          <LoadError error={contractors.error} onRetry={() => void contractors.refetch()} />
        ) : (
          <SearchPicker
            label={t('moveWork.to')}
            query={query}
            onQueryChange={(typed) => {
              setQuery(typed);
              clear('contractor');
            }}
            items={items}
            chosen={chosen}
            onPick={(item) => !form.busy && pick(item)}
            emptyText={
              search
                ? t('moveWork.notFound', { search, stage: stage.name })
                : t('moveWork.nobody', { stage: stage.name })
            }
            loading={query.trim() !== search || contractors.isPending || contractors.isPlaceholderData}
            hint={t('moveWork.toHint', { stage: stage.name })}
            error={errors.contractor}
          />
        )}
      </div>
      {chosen &&
        (isReading(issuing) ? (
          <ListSkeleton rows={3} />
        ) : !rates ? (
          <LoadError error={issuing.error} onRetry={() => void issuing.refetch()} />
        ) : modelRate === null ? (
          <div className="flex flex-col items-start gap-2">
            <NoModelRate part={part.name} productId={workOrder.product.id} />
          </div>
        ) : (
          <RateQuestion
            part={part.name}
            contractorName={chosen.title}
            modelRate={modelRate}
            issuing={rates}
            answer={answer}
            onChange={(change) => {
              setAnswer((before) => ({ ...before, ...change }));
              clear('rate');
            }}
            errors={errors.rate ?? {}}
            disabled={form.busy}
            chips={chips}
          />
        ))}
      <TextField
        label={t('issue.days')}
        inputMode="numeric"
        autoComplete="off"
        disabled={form.busy}
        value={toPersianDigits(days)}
        onChange={(event) => {
          setDays(typedDigits(event.target.value, 3));
          clear('days');
        }}
        hint={due ? t('issue.daysHint', { date: formatWeekdayDay(due) }) : t('issue.daysEmpty')}
        error={errors.days}
        className="sm:w-40"
      />
      {/* Always present, so a screen reader hears what is said in it as the form is filled in. */}
      <div aria-live="polite" className="flex flex-col gap-3">
        {after && <p className="text-sm text-body">{movedText(him.fullName, after)}</p>}
        {after && after.reworkMoved > 0 && (
          <Notice tone="warning">
            {t('moveWork.reworkMoved', { count: digits(after.reworkMoved), name: him.fullName })}
          </Notice>
        )}
        {after && chosen && rate !== null && (
          <div className="flex flex-col gap-1">
            <span className="text-xs text-muted">
              {t('moveWork.pay', { count: digits(pieces), name: chosen.title })}
            </span>
            <Money amount={payOf(pieces, rate)} large />
          </div>
        )}
      </div>
      {errors.form && <Notice tone="danger">{errors.form}</Notice>}
      <div className="flex flex-wrap gap-3">
        <Button type="submit" busy={form.busy}>
          {after && chosen
            ? t('moveWork.saveCount', { count: digits(pieces), name: chosen.title })
            : t('moveWork.save')}
        </Button>
        <Button variant="secondary" onClick={form.close} disabled={form.busy}>
          {t('rates.form.cancel')}
        </Button>
      </div>
    </InsetForm>
  );
}

/** «۲۵ تکه پیش علی رضایی می‌ماند، ۱۰ تای آن برای تعمیر», or that nothing does. */
function movedText(name: string, after: { pieces: number; rework: number }): string {
  if (after.pieces === 0) {
    return t('moveWork.nothingStays', { name });
  }

  return after.rework > 0
    ? t('moveWork.staysRework', { count: digits(after.pieces), rework: digits(after.rework), name })
    : t('moveWork.stays', { count: digits(after.pieces), name });
}
