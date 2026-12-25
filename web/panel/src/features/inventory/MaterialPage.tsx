import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useParams } from 'react-router';
import { fieldCode, toProblem } from '@yalfan/shared/api/problem';
import { Card } from '@yalfan/shared/ui/Card';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { Notice } from '@yalfan/shared/ui/Notice';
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
import { UnitChips } from './UnitChips';

const back = { to: '/materials', label: t('materials.back') };

/**
 * One material (task 6.1). As on the other records' pages there is no save button: the name and the low level are
 * edited where they stand, a unit is saved as it is pressed, and a switch turns the material on and off.
 */
export function MaterialPage() {
  const { id = '' } = useParams();
  const queryClient = useQueryClient();
  const key = materialKey(id);
  const material = useQuery({ queryKey: key, queryFn: () => materialsApi.get(id) });
  // One change after another, each from the last answer: leaving the low level by pressing a unit starts two saves
  // in one gesture, and each sends all three fields (ADR 0025).
  const write = useSerialWrites<Material>(key, () => {
    void queryClient.invalidateQueries({ queryKey: materialSearchesKey });
  });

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
          <LoadError error={material.error} onRetry={() => void material.refetch()} />
        )}
      </div>
    );
  }

  return (
    <div key={material.data.id} className="flex max-w-3xl flex-col gap-6">
      <PageHeader back={back} />
      <MaterialCard material={material.data} write={write} />
    </div>
  );
}

function MaterialCard({ material, write }: { material: Material; write: Write<Material> }) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string>();
  const [unitError, setUnitError] = useState<string>();

  const update = (change: Partial<MaterialFields>) =>
    write((current) => materialsApi.update(current.id, { ...current, ...change }));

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

  async function setUnit(unit: string) {
    setBusy(true);
    try {
      await update({ unit });
      setUnitError(undefined);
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
    <Card>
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
                () => update({ name }),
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

      <Field label={t('materials.unit')}>
        <UnitChips
          unit={material.unit}
          onPick={(unit) => {
            if (unit !== material.unit) {
              void setUnit(unit);
            }
          }}
          disabled={busy}
        />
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
