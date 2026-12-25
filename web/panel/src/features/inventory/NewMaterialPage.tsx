import { useQueryClient } from '@tanstack/react-query';
import { useRef, useState, type FormEvent } from 'react';
import { fieldCode, toProblem } from '@yalfan/shared/api/problem';
import { Button } from '@yalfan/shared/ui/Button';
import { FormCard } from '@yalfan/shared/ui/Card';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { Notice } from '@yalfan/shared/ui/Notice';
import { TextField } from '@yalfan/shared/ui/TextField';
import { refusalMessage } from '../../shared/api/refusal';
import { errorMessage, t } from '../../shared/i18n/fa';
import { Field, FormActions, FormFields } from '../../shared/ui/Form';
import { PageHeader } from '../../shared/ui/PageHeader';
import { toast } from '../../shared/ui/toasts';
import { amountMaxLength, readAmount, typedAmount, unitWord } from './amounts';
import { materialSearchesKey, materialsApi } from './materialsApi';
import { UnitChips } from './UnitChips';

interface Errors {
  name?: string;
  unit?: string;
  lowLevel?: string;
  form?: string;
}

/**
 * New materials, one after another: the workshop has dozens, typed in one sitting, so a saved one empties the form
 * and leaves the page open on the next name instead of going to its own page. The unit stays as it was, since a
 * run of hardware is all counted in pieces; the first one is chosen, never given, because a wrong unit is seen late.
 */
export function NewMaterialPage() {
  const queryClient = useQueryClient();
  const nameBox = useRef<HTMLInputElement>(null);

  const [name, setName] = useState('');
  const [unit, setUnit] = useState<string | null>(null);
  const [lowLevel, setLowLevel] = useState('');
  const [errors, setErrors] = useState<Errors>({});
  const [saving, setSaving] = useState(false);

  async function submit(event: FormEvent) {
    event.preventDefault();
    const level = unit === null ? undefined : readAmount(lowLevel, unit);
    const found: Errors = {
      name: name.trim() === '' ? errorMessage('inventory.name_required') : undefined,
      unit: unit === null ? errorMessage('inventory.unit_unknown') : undefined,
      lowLevel: level?.error,
    };
    setErrors(found);
    if (unit === null || level?.amount === undefined || found.name) {
      return;
    }

    setSaving(true);
    try {
      const created = await materialsApi.create({ name, unit, lowLevel: level.amount });
      void queryClient.invalidateQueries({ queryKey: materialSearchesKey });
      toast(t('newMaterial.saved', { name: created.name }));
      setName('');
      setLowLevel('');
      nameBox.current?.focus();
    } catch (error) {
      setErrors(refusedFields(error));
    } finally {
      setSaving(false);
    }
  }

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader title={t('newMaterial.title')} back={{ to: '/materials', label: t('materials.back') }} />

      <FormCard onSubmit={submit} gap={8}>
        <FormFields>
          <TextField
            ref={nameBox}
            label={t('newMaterial.name')}
            hint={t('newMaterial.nameHint')}
            value={name}
            onChange={(event) => setName(event.target.value)}
            error={errors.name}
            maxLength={100}
            autoComplete="off"
            autoFocus
          />
          <Field label={t('materials.unit')} hint={t('newMaterial.unitHint')}>
            <UnitChips
              unit={unit}
              onPick={(picked) => {
                setUnit(picked);
                setErrors((before) => ({ ...before, unit: undefined, lowLevel: undefined }));
              }}
            />
            {errors.unit && <FieldError>{errors.unit}</FieldError>}
          </Field>
          <TextField
            label={unit === null ? t('newMaterial.lowLevel') : t('newMaterial.lowLevelIn', { unit: unitWord(unit) })}
            hint={t('newMaterial.lowLevelHint')}
            value={lowLevel}
            onChange={(event) => {
              setLowLevel(typedAmount(event.target.value));
              setErrors((before) => ({ ...before, lowLevel: undefined }));
            }}
            error={errors.lowLevel}
            maxLength={amountMaxLength}
            inputMode="decimal"
            autoComplete="off"
          />
        </FormFields>

        <FormActions>
          {errors.form && <Notice tone="danger">{errors.form}</Notice>}
          <Button type="submit" busy={saving} className="self-start">
            {t('newMaterial.save')}
          </Button>
        </FormActions>
      </FormCard>
    </div>
  );
}

/** Where the API's refusal belongs: one of the three fields, or the whole form. */
function refusedFields(error: unknown): Errors {
  const problem = toProblem(error);
  if (problem.code === 'inventory.name_taken') {
    return { name: errorMessage(problem.code) };
  }

  const fields: Errors = {};
  for (const field of ['name', 'unit', 'lowLevel'] as const) {
    if (fieldCode(problem, field)) {
      fields[field] = refusalMessage(error, field);
    }
  }

  return Object.keys(fields).length > 0 ? fields : { form: refusalMessage(error) };
}
