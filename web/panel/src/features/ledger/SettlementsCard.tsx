import { useId, type RefObject } from 'react';
import { formatDate } from '@yalfan/shared/format/dates';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../../shared/i18n/fa';
import { Button } from '@yalfan/shared/ui/Button';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { TextLink } from '../../shared/ui/Links';
import { Money } from '@yalfan/shared/ui/Money';
import { workOrderAddress } from '../production/receiveSteps';
import type { ContractorAccount } from './accountApi';
import { Balance } from './Balance';
import { newestFirst, type Settlement } from './settling';

const digits = (value: number) => toPersianDigits(String(value));

/**
 * «تسویه‌ها» (task 2.10b, ADR 0040, as drawn in 2.0): each settlement, the last one first, with its day,
 * its work orders, what they earned and the account's balance at its moment, both added up by the API
 * from the entries and never moved later, and «چاپ رسید» for each (2.10c, ADR 0040 point 32). Not drawn
 * before the first settlement. `heading` takes the focus after a settlement that opens no payment, so
 * the keyboard lands where the new one is.
 */
export function SettlementsCard({
  account,
  heading,
  onPrint,
  printDisabled,
}: {
  account: ContractorAccount;
  heading: RefObject<HTMLHeadingElement | null>;
  onPrint: (settlementId: string) => void;
  printDisabled: boolean;
}) {
  const titleId = useId();
  if (account.settlements.length === 0) {
    return null;
  }

  return (
    <Card labelledBy={titleId} gap={4}>
      <CardHeader id={titleId} title={t('settle.settlements')} hint={t('settle.settlementsHint')} heading={heading} />
      <ul className="flex flex-col divide-y divide-line-soft">
        {newestFirst(account.settlements).map((settlement) => (
          <Row
            key={settlement.id}
            settlement={settlement}
            name={account.contractor.fullName}
            onPrint={() => onPrint(settlement.id)}
            printDisabled={printDisabled}
          />
        ))}
      </ul>
    </Card>
  );
}

interface RowProps {
  settlement: Settlement;
  name: string;
  onPrint: () => void;
  printDisabled: boolean;
}

/**
 * One settlement: its number and day, its work orders, each opening its page, its work and the balance then,
 * and its receipt, printed only when asked: a quiet button that never takes the focus (as the slip's, 2.9d).
 */
function Row({ settlement, name, onPrint, printDisabled }: RowProps) {
  const { number, recordedAt, workOrders, work, balance } = settlement;

  return (
    <li className="flex flex-col gap-3 py-3 sm:flex-row sm:items-start sm:justify-between">
      <div className="flex min-w-0 flex-col gap-1">
        <span className="font-bold">{t('workOrder.settled', { number: digits(number) })}</span>
        <span className="text-sm text-muted">{formatDate(recordedAt)}</span>
        <span className="flex flex-wrap items-baseline gap-x-1">
          {workOrders.map((workOrder, index) => (
            // The comma holds on to the number before it, as in writing: «برگهٔ کار ۲، برگهٔ کار ۳». The link's own
            // size, so the line is as tall as the link and not the page's larger text.
            <span key={workOrder.id} className="text-sm">
              <TextLink to={workOrderAddress(workOrder.id)}>
                {t('workOrder.title', { number: digits(workOrder.number) })}
              </TextLink>
              {index < workOrders.length - 1 && <span className="text-muted">{t('list.comma')}</span>}
            </span>
          ))}
        </span>
        <Button
          variant="link"
          disabled={printDisabled}
          onClick={onPrint}
          aria-label={t('receipt.printLabel', { number: digits(number) })}
          className="-ms-1 self-start"
        >
          {t('receipt.print')}
        </Button>
      </div>
      <div className="flex shrink-0 flex-col gap-3 sm:items-end">
        <div className="flex flex-col gap-0.5">
          <span className="text-xs text-muted">{t('account.kind.work')}</span>
          <Money amount={work} />
        </div>
        <div className="flex flex-col gap-0.5">
          <span className="text-xs text-muted">{t('settle.balanceThen')}</span>
          <Balance name={name} balance={balance} large={false} />
        </div>
      </div>
    </li>
  );
}
