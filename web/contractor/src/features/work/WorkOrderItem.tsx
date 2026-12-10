import { toPersianDigits } from '@yalfan/shared/format/digits';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import type { OwnWorkOrder } from '../../shared/api/own';
import { t } from '../../shared/i18n/fa';
import { AppLink } from '../../shared/ui/Links';
import { doneLine, jobOf, outLine, returnLine, stateOf, workOrderAddress } from './work';

/**
 * One work order in a list, the whole row a link to its page, large enough for a thumb: its number
 * and state, what it sews, and how much is with him and till when, or what became of it once all is
 * back.
 */
export function WorkOrderItem({ workOrder }: { workOrder: OwnWorkOrder }) {
  const state = stateOf(workOrder);
  const withHim = workOrder.outstanding > 0;

  return (
    <li>
      <AppLink
        to={workOrderAddress(workOrder.id)}
        className="-mx-2 flex flex-col gap-1 rounded-lg px-2 py-3 hover:bg-subtle focus-visible:outline-2 focus-visible:outline-brand"
      >
        <span className="flex items-center justify-between gap-2">
          <span className="font-bold text-brand">
            {t('work.workOrder', { number: toPersianDigits(String(workOrder.number)) })}
          </span>
          {state && <StatusBadge tone={state.tone}>{state.word}</StatusBadge>}
        </span>
        <span className="text-ink-soft">{jobOf(workOrder)}</span>
        {withHim ? (
          <>
            <span className="text-sm text-body">{outLine(workOrder)}</span>
            <span className={`text-sm ${workOrder.isLate ? 'text-warning' : 'text-muted'}`}>
              {returnLine(workOrder)}
            </span>
          </>
        ) : (
          <span className="text-sm text-body">{doneLine(workOrder)}</span>
        )}
      </AppLink>
    </li>
  );
}

/** A list of work orders, a line between each. */
export function WorkOrderList({ workOrders }: { workOrders: OwnWorkOrder[] }) {
  return (
    <ul className="-my-3 flex flex-col divide-y divide-line-soft">
      {workOrders.map((workOrder) => (
        <WorkOrderItem key={workOrder.id} workOrder={workOrder} />
      ))}
    </ul>
  );
}
