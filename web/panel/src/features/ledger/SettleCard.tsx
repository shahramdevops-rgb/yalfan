import { useId, useLayoutEffect, useRef, useState } from 'react';
import { toProblem } from '@yalfan/shared/api/problem';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { errorMessage, t } from '../../shared/i18n/fa';
import { Button } from '@yalfan/shared/ui/Button';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { ConfirmDialog } from '../../shared/ui/Dialog';
import { TextLink } from '../../shared/ui/Links';
import { Money } from '@yalfan/shared/ui/Money';
import { Notice } from '@yalfan/shared/ui/Notice';
import { SummaryRow } from '../../shared/ui/SummaryRow';
import { jobTitle } from '../production/issueSteps';
import { workOrderAddress } from '../production/receiveSteps';
import { accountApi, type ContractorAccount } from './accountApi';
import { Balance } from './Balance';
import {
  meansStale,
  settlementRequest,
  ticked as tickedOf,
  tickedWork,
  whyNotYet,
  type UnsettledWorkOrder,
} from './settling';

const digits = (value: number) => toPersianDigits(String(value));

interface SettleCardProps {
  account: ContractorAccount;
  /** The question before the settlement is open: the page's one form (`useOneForm`). */
  asking: boolean;
  onAsk: () => void;
  onClose: () => void;
  busy: boolean;
  setBusy: (busy: boolean) => void;
  /** The account as the settlement answered it, and the work orders it was sent with. */
  onSettled: (next: ContractorAccount, sent: readonly UnsettledWorkOrder[]) => void;
  /** Reads the account again, after a refusal that means the page no longer shows it as it is. */
  onStale: () => Promise<void>;
}

/** Why the last settlement was refused, and how many settlements the account had then. */
interface Refusal {
  code: string;
  settlements: number;
}

/**
 * «برگه‌های کار تسویه‌نشده» (task 2.10b, ADR 0040, as drawn in 2.0): his work orders not settled yet, the
 * finished ones ticked, the others with why not yet; what the ticked earned together, and the settlement
 * after a question, because nobody takes a settlement back. Every staff role settles (ADR 0040 point 10).
 * A plain list, not a `DataTable`, whose rows are drawn twice: each work order would have two ticks.
 */
export function SettleCard({ account, asking, onAsk, onClose, busy, setBusy, onSettled, onStale }: SettleCardProps) {
  const titleId = useId();
  const { unsettledWorkOrders: workOrders, contractor } = account;
  // What was unticked, not what was ticked: a work order finished while the page is open comes ticked.
  const [unticked, setUnticked] = useState<ReadonlySet<string>>(new Set());
  const [saving, setSaving] = useState(false);
  const [refusal, setRefusal] = useState<Refusal | null>(null);
  const button = useRef<HTMLButtonElement>(null);
  const heading = useRef<HTMLHeadingElement>(null);

  const ticked = tickedOf(workOrders, unticked);
  const settleable = workOrders.some((workOrder) => workOrder.isSettleable);

  // The button waited while it was saved and the focus fell from it: after a refusal it goes back, once
  // the button can take it again, unless the person has put it somewhere since. When the account read
  // again leaves nothing to settle, the button is no longer drawn, as when his lost settlement turns
  // out saved: the focus goes to the card's title then, over the refusal and the list it speaks of.
  useLayoutEffect(() => {
    if (refusal && !saving && document.activeElement === document.body) {
      if (button.current) {
        button.current.focus({ preventScroll: true });
      } else {
        heading.current?.focus();
      }
    }
  }, [refusal, saving, settleable]);

  function toggle(id: string) {
    setRefusal(null);
    setUnticked((before) => {
      const next = new Set(before);
      if (!next.delete(id)) {
        next.add(id);
      }
      return next;
    });
  }

  async function settle() {
    onClose();
    const sent = ticked;
    setBusy(true);
    setSaving(true);
    setRefusal(null);
    try {
      onSettled(await accountApi.settle(contractor.id, settlementRequest(sent)), sent);
    } catch (refused) {
      const { code } = toProblem(refused);
      if (meansStale(code)) {
        await onStale();
      }

      setRefusal({ code, settlements: account.settlements.length });
    } finally {
      setBusy(false);
      setSaving(false);
    }
  }

  return (
    <Card labelledBy={titleId} gap={4}>
      <CardHeader id={titleId} title={t('settle.title')} hint={t('settle.hint')} heading={heading} />
      {workOrders.length === 0 ? (
        <p className="text-muted">{t('settle.none')}</p>
      ) : (
        <ul className="flex flex-col divide-y divide-line-soft">
          {workOrders.map((workOrder) => (
            <Row
              key={workOrder.id}
              workOrder={workOrder}
              on={ticked.includes(workOrder)}
              onToggle={() => toggle(workOrder.id)}
              disabled={busy}
            />
          ))}
        </ul>
      )}
      {/* While nothing can be settled yet, a sum of nothing and a button that waits would only be in the way. */}
      {settleable && (
        <>
          <div className="flex flex-col gap-1 border-t border-line-soft pt-4">
            <span className="text-sm text-body">{t('settle.sum')}</span>
            <Money amount={tickedWork(ticked)} large />
          </div>
          <p className="text-sm text-muted">{t('settle.note')}</p>
        </>
      )}
      {/* Always present, so a screen reader hears a refusal as it comes. */}
      <div aria-live="polite" className="empty:hidden">
        {refusal && <Refused refusal={refusal} settlements={account.settlements.length} />}
      </div>
      {settleable && (
        <div className="flex">
          <Button ref={button} disabled={ticked.length === 0 || busy} busy={saving} onClick={onAsk}>
            {ticked.length === 0 ? t('settle.noneTicked') : t('settle.save', { count: digits(ticked.length) })}
          </Button>
        </div>
      )}
      {asking && ticked.length > 0 && (
        <SettleQuestion account={account} ticked={ticked} onConfirm={() => void settle()} onCancel={onClose} />
      )}
    </Card>
  );
}

interface RowProps {
  workOrder: UnsettledWorkOrder;
  on: boolean;
  onToggle: () => void;
  disabled: boolean;
}

/** One work order: ticked by its own box, named by its number and what it sews, with what it earned. */
function Row({ workOrder, on, onToggle, disabled }: RowProps) {
  const box = useId();
  const detail = useId();
  const { number, product, part, accepted, rejected, work, isSettleable } = workOrder;
  const why = whyNotYet(workOrder);

  return (
    <li className="flex items-start gap-3 py-3">
      <input
        id={box}
        type="checkbox"
        checked={on}
        onChange={onToggle}
        disabled={disabled || !isSettleable}
        aria-describedby={detail}
        className="mt-1 size-5 shrink-0 accent-brand disabled:opacity-50"
      />
      {/* On a phone the amount goes under the words, which would otherwise be squeezed beside it. */}
      <div className="flex min-w-0 flex-1 flex-col gap-2 sm:flex-row sm:items-start sm:justify-between sm:gap-4">
        <div className="flex min-w-0 flex-col gap-0.5">
          <label htmlFor={box} className={isSettleable ? 'text-ink' : 'text-muted'}>
            {t('workOrder.title', { number: digits(number) })}
            {t('list.separator')}
            {jobTitle(part, product)}
          </label>
          <span id={detail} className="flex flex-col gap-0.5 text-sm">
            <span className="text-muted">
              {rejected > 0
                ? t('settle.piecesRejected', { count: digits(accepted), rejected: digits(rejected) })
                : t('settle.pieces', { count: digits(accepted) })}
            </span>
            {why && <span className="text-warning-strong">{why}</span>}
          </span>
          {why && (
            <span>
              <TextLink to={workOrderAddress(workOrder.id)}>{t('settle.see', { number: digits(number) })}</TextLink>
            </span>
          )}
        </div>
        <span className="shrink-0">
          <Money amount={work} muted={!isSettleable} />
        </span>
      </div>
    </li>
  );
}

/** Why the settlement was refused; and once a settlement has come since, that it may be this very one. */
function Refused({ refusal, settlements }: { refusal: Refusal; settlements: number }) {
  if (refusal.code === 'ledger.account_changed' || settlements !== refusal.settlements) {
    return <Notice tone="warning">{t('settle.changed')}</Notice>;
  }

  return <Notice tone="danger">{errorMessage(refusal.code)}</Notice>;
}

interface SettleQuestionProps {
  account: ContractorAccount;
  ticked: readonly UnsettledWorkOrder[];
  onConfirm: () => void;
  onCancel: () => void;
}

/**
 * The question before the settlement (ADR 0030: nobody takes it back): which work orders, what they
 * earned, and that it moves no money, so the balance stays as it is and a payment is recorded apart.
 */
function SettleQuestion({ account, ticked, onConfirm, onCancel }: SettleQuestionProps) {
  const name = account.contractor.fullName;
  const count = digits(ticked.length);

  return (
    <ConfirmDialog
      title={t('settle.askTitle', { count, name })}
      confirmLabel={t('settle.save', { count })}
      confirmVariant="primary"
      onConfirm={onConfirm}
      onCancel={onCancel}
    >
      <ul className="flex flex-col gap-1 text-ink">
        {ticked.map((workOrder) => (
          <li key={workOrder.id}>
            {t('workOrder.title', { number: digits(workOrder.number) })}
            {t('list.separator')}
            {jobTitle(workOrder.part, workOrder.product)}
          </li>
        ))}
      </ul>
      <dl className="flex flex-col gap-3 border-t border-line-soft pt-3">
        <SummaryRow label={t('settle.askWork')} beside>
          <Money amount={tickedWork(ticked)} large />
        </SummaryRow>
      </dl>
      <div className="flex flex-col gap-1 border-t border-line-soft pt-3">
        <span className="text-xs text-muted">{t('settle.askBalance')}</span>
        <Balance name={name} balance={account.balance} large={false} />
      </div>
      <p className="text-sm text-muted">{t('settle.askNote')}</p>
    </ConfirmDialog>
  );
}
