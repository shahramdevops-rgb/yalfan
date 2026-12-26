import { useRef, type ReactNode } from 'react';
import { formatDay } from '@yalfan/shared/format/dates';
import { Button } from '@yalfan/shared/ui/Button';
import { Card } from '@yalfan/shared/ui/Card';
import { Notice } from '@yalfan/shared/ui/Notice';
import { StatusBadge } from '@yalfan/shared/ui/StatusBadge';
import { t } from '../../shared/i18n/fa';
import { useOneForm } from '../../shared/ui/useOneForm';
import { useOthersChanges } from '../../shared/ui/useOthersChanges';
import { amountText } from './amounts';
import { CountForm } from './CountForm';
import type { Material } from './materialsApi';
import { MovementsCard } from './MovementsCard';
import { PurchaseForm } from './PurchaseForm';
import { isLow, stands, type Stock } from './stock';
import { TakeBackMovement } from './TakeBackMovement';

/** The forms of the page, one open at a time; a row taken back is named by its id. */
type StockFormName = 'purchase' | 'count' | `takeBack:${string}`;

interface StockSectionProps {
  material: Material;
  stock: Stock;
  /** The material's name and its switch, at the top of the first card. */
  head: ReactNode;
  onSaved: (next: Stock) => void;
  onStale: () => Promise<void>;
}

/**
 * What there is of a material, buying and counting it, and every row it comes from (task 6.2b, ADR 0004). All of it is
 * every staff role's. A row recorded by someone else while the page is open closes its form and is said, because what
 * was being typed was typed from another stock.
 */
export function StockSection({ material, stock, head, onSaved, onStale }: StockSectionProps) {
  const others = useOthersChanges(stock.revision);
  const form = useOneForm<StockFormName>(stock.revision);
  const purchaseButton = useRef<HTMLButtonElement>(null);
  const countButton = useRef<HTMLButtonElement>(null);
  const movementsHeading = useRef<HTMLHeadingElement>(null);

  const takingBack = stock.movements.find((movement) => form.open === `takeBack:${movement.id}` && stands(movement));
  const shared = {
    stock,
    busy: form.busy,
    setBusy: form.setBusy,
    onSaved: (next: Stock) => {
      others.saved(next.revision);
      form.close();
      onSaved(next);
    },
    onStale,
    onClose: form.close,
  };
  // The first thing to do with a new material is to count what there is of it.
  const counted = stock.onHand !== null;

  return (
    <>
      <Card>
        {head}
        {others.changed && (
          <div role="alert">
            <Notice tone="warning">{t('stock.changed')}</Notice>
          </div>
        )}
        <OnHand stock={stock} low={material.isActive && isLow({ onHand: stock.onHand, lowLevel: material.lowLevel })} />
        {form.open === 'purchase' ? (
          <PurchaseForm {...shared} line={purchaseButton} />
        ) : form.open === 'count' ? (
          <CountForm {...shared} line={countButton} />
        ) : (
          <div className="flex flex-wrap gap-3">
            <Button
              ref={purchaseButton}
              variant={counted ? 'primary' : 'secondary'}
              disabled={form.busy}
              onClick={() => form.show('purchase')}
            >
              {t('purchase.open')}
            </Button>
            <Button
              ref={countButton}
              variant={counted ? 'secondary' : 'primary'}
              disabled={form.busy}
              onClick={() => form.show('count')}
            >
              {t('count.open')}
            </Button>
          </div>
        )}
      </Card>

      <MovementsCard
        stock={stock}
        disabled={form.busy}
        onTakeBack={(movement) => form.show(`takeBack:${movement.id}`)}
        heading={movementsHeading}
      />
      {takingBack && (
        <TakeBackMovement key={takingBack.id} {...shared} movement={takingBack} returnFocus={movementsHeading} />
      )}
    </>
  );
}

/** What there is, as large as it matters, and under it how far to believe it: the day it was counted. */
function OnHand({ stock, low }: { stock: Stock; low: boolean }) {
  const { onHand, countedOn, boughtSince, unit } = stock;
  const bought = boughtSince > 0 ? amountText(boughtSince, unit) : null;

  return (
    <dl className="flex flex-col gap-1 rounded-xl bg-brand-soft p-4">
      <dt className="text-sm text-body">{t('stock.onHand')}</dt>
      <dd className="flex flex-col gap-1">
        <span className="flex flex-wrap items-center gap-3">
          <span className="text-2xl font-bold">
            {onHand === null ? t('stock.notCounted') : amountText(onHand, unit)}
          </span>
          {low && <StatusBadge tone="warning">{t('stock.low')}</StatusBadge>}
        </span>
        <span className="text-sm text-body">
          {countedOn === null
            ? bought
              ? t('stock.unknownBought', { amount: bought })
              : t('stock.unknown')
            : bought
              ? t('stock.countedAndBought', { date: formatDay(countedOn), amount: bought })
              : t('stock.countedOn', { date: formatDay(countedOn) })}
        </span>
      </dd>
    </dl>
  );
}
