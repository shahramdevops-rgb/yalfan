import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useId, useState, type ReactNode } from 'react';
import { useParams } from 'react-router';
import { fieldCode, toProblem } from '@yalfan/shared/api/problem';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { Notice } from '@yalfan/shared/ui/Notice';
import { isReading, useOnlyKept } from '../../shared/api/reading';
import { attempt, refusalMessage } from '../../shared/api/refusal';
import { useSerialWrites, type Write } from '../../shared/api/serialWrites';
import { t } from '../../shared/i18n/fa';
import { Field } from '../../shared/ui/Form';
import { InlineName } from '../../shared/ui/InlineName';
import { PageHeader } from '../../shared/ui/PageHeader';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { Switch } from '../../shared/ui/Switch';
import { amountMaxLength, amountText, readAmount, typedAmount, typedFrom, unitWord } from './amounts';
import { materialKey, materialsApi, materialSearchesKey, type Material, type MaterialFields } from './materialsApi';
import { stands, type Stock } from './stock';
import { lowKey, stockApi, stockKey } from './stockApi';
import { StockSection } from './StockSection';
import { UnitChips } from './UnitChips';

const back = { to: '/materials', label: t('materials.back') };

/**
 * One material: what there is of it, buying and counting it (task 6.2b), and what it is (task 6.1). As on the other
 * records' pages what it is has no save button: the name and the low level are edited where they stand, a unit is
 * saved as it is pressed, and a switch turns the material on and off. Its unit and its low level stand last, since
 * they are set once.
 */
export function MaterialPage() {
  const { id = '' } = useParams();
  const queryClient = useQueryClient();
  const key = materialKey(id);
  const material = useQuery({ queryKey: key, queryFn: () => materialsApi.get(id) });
  // Read afresh when the page opens: rows are typed from what it shows.
  const stock = useQuery({ queryKey: stockKey(id), queryFn: () => stockApi.get(id) });
  const onlyKept = useOnlyKept(stock, id);
  const listsChanged = () => {
    void queryClient.invalidateQueries({ queryKey: materialSearchesKey });
    void queryClient.invalidateQueries({ queryKey: lowKey });
  };
  // One change after another, each from the last answer: leaving the low level by pressing a unit starts two saves
  // in one gesture, and each sends all three fields (ADR 0025).
  const write = useSerialWrites<Material>(key, listsChanged);

  if (material.isPending) {
    return <ListSkeleton rows={4} />;
  }

  if (material.isError) {
    return (
      <div className="flex max-w-3xl flex-col gap-4">
        <PageHeader back={back} />
        {toProblem(material.error).code === 'inventory.material_not_found' ? (
          <p className="text-body">{t('materials.missing')}</p>
        ) : (
          <LoadError
            error={material.error}
            // Its stock too, which the same line lost, or it would have to be asked for once more.
            onRetry={() => {
              void material.refetch();
              void stock.refetch();
            }}
          />
        )}
      </div>
    );
  }

  const head = <MaterialHead material={material.data} write={write} />;
  const known = isReading(stock) || onlyKept ? undefined : stock.data;

  return (
    <div key={material.data.id} className="flex max-w-3xl flex-col gap-6">
      <PageHeader back={back} />
      {known ? (
        <StockSection
          material={material.data}
          stock={known}
          head={head}
          onSaved={(next) => {
            queryClient.setQueryData(stockKey(id), next);
            listsChanged();
          }}
          // The unit too: one changed meanwhile refuses a row as well, and is the material's.
          onStale={async () => {
            await Promise.all([stock.refetch(), material.refetch()]);
          }}
        />
      ) : (
        <Card>
          {head}
          {stock.isError ? (
            <LoadError error={stock.error} onRetry={() => void stock.refetch()} />
          ) : (
            <ListSkeleton rows={2} />
          )}
        </Card>
      )}
      <SettingsCard
        material={material.data}
        stock={known}
        write={write}
        // The stock is in the unit, and a row is sent in the one it was typed in.
        onUnitChanged={async () => {
          await stock.refetch();
        }}
      />
    </div>
  );
}

interface PartProps {
  material: Material;
  write: Write<Material>;
}

/** Its name, edited where it stands, and its switch. */
function MaterialHead({ material, write }: PartProps): ReactNode {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string>();

  async function setActive(isActive: boolean) {
    setBusy(true);
    setError(
      await attempt(
        () => write((current) => materialsApi.setActive(current.id, isActive)),
        () => undefined,
      ),
    );
    setBusy(false);
  }

  return (
    <>
      <div className="flex items-start gap-4">
        <div className="flex min-w-0 flex-1 flex-col gap-1 pt-1">
          <InlineName
            large
            heading
            value={material.name}
            muted={!material.isActive}
            maxLength={100}
            onSave={(name) =>
              attempt(
                () => write((current) => materialsApi.update(current.id, { ...current, name })),
                () => undefined,
                'name',
              )
            }
          />
        </div>
        <div className="flex shrink-0 flex-col items-center gap-1 pt-1">
          <span className="text-xs text-muted">{t('list.columnActive')}</span>
          <Switch
            checked={material.isActive}
            onChange={(isActive) => void setActive(isActive)}
            label={t('list.activeLabel', { name: material.name })}
            disabled={busy}
          />
        </div>
      </div>

      {!material.isActive && <Notice tone="warning">{t('materials.inactiveNote')}</Notice>}
      {error && <FieldError>{error}</FieldError>}
    </>
  );
}

interface SettingsCardProps extends PartProps {
  /** Undefined until it is read. */
  stock: Stock | undefined;
  onUnitChanged: () => Promise<void>;
}

/** What it is counted in and when to say it is running out: set once, and seldom changed. */
function SettingsCard({ material, stock, write, onUnitChanged }: SettingsCardProps) {
  const titleId = useId();
  const [busy, setBusy] = useState(false);
  const [unitError, setUnitError] = useState<string>();

  const update = (change: Partial<MaterialFields>) =>
    write((current) => materialsApi.update(current.id, { ...current, ...change }));
  // «۵۰ متر» must not become «۵۰ طاقه» (ADR 0004 point 23), so while a row stands the unit is only said.
  const kept = stock?.movements.some(stands);

  async function setUnit(unit: string) {
    setBusy(true);
    try {
      await update({ unit });
      setUnitError(undefined);
      await onUnitChanged();
    } catch (refused) {
      // The low level is what the new unit cannot hold, so the sentence under the units names it.
      setUnitError(
        fieldCode(toProblem(refused), 'lowLevel') === 'quantity.too_precise'
          ? t('materials.unitRefused', { unit: unitWord(unit) })
          : refusalMessage(refused),
      );
    } finally {
      setBusy(false);
    }
  }

  return (
    <Card labelledBy={titleId}>
      <CardHeader id={titleId} title={t('materials.settings')} />
      <Field label={t('materials.unit')} hint={kept ? t('materials.unitKept') : undefined}>
        {stock && !kept ? (
          <UnitChips
            unit={material.unit}
            onPick={(unit) => {
              if (unit !== material.unit) {
                void setUnit(unit);
              }
            }}
            disabled={busy}
          />
        ) : (
          <p className="text-ink">{unitWord(material.unit)}</p>
        )}
        {unitError && <FieldError>{unitError}</FieldError>}
      </Field>

      <Field label={t('materials.lowLevel')} hint={t('materials.lowLevelHint')}>
        <div className="flex">
          <InlineName
            allowEmpty
            inputMode="decimal"
            value={typedFrom(material.lowLevel)}
            display={material.lowLevel === null ? undefined : amountText(material.lowLevel, material.unit)}
            label={t('materials.lowLevel')}
            placeholder={t('materials.lowLevelEmpty')}
            maxLength={amountMaxLength}
            onSave={(text) => {
              const read = readAmount(typedAmount(text), material.unit);
              return read.error !== undefined
                ? Promise.resolve(read.error)
                : attempt(
                    () => update({ lowLevel: read.amount }),
                    // The level that refused a unit is another one now.
                    () => setUnitError(undefined),
                    'lowLevel',
                  );
            }}
          />
        </div>
      </Field>
    </Card>
  );
}
