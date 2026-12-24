import { useQueryClient } from '@tanstack/react-query';
import { useId, useRef, useState, type FormEvent, type KeyboardEvent, type RefObject } from 'react';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { fieldCode, toProblem } from '@yalfan/shared/api/problem';
import { Button } from '@yalfan/shared/ui/Button';
import { Notice } from '@yalfan/shared/ui/Notice';
import { TextField } from '@yalfan/shared/ui/TextField';
import { refusalMessage } from '../../shared/api/refusal';
import type { Write } from '../../shared/api/serialWrites';
import { errorMessage, t } from '../../shared/i18n/fa';
import { InsetForm } from '../../shared/ui/Form';
import {
  measureLabels,
  measureNames,
  measuresText,
  readMeasures,
  sameMeasures,
  typedFrom,
  typedMeasure,
  type MeasureErrors,
  type Measures,
} from './measures';
import { productKey, productsApi, type ProductDetails } from './productsApi';

interface StoreMeasuresProps {
  product: ProductDetails;
  write: Write<ProductDetails>;
}

/** What is measured: one of the model's sizes, or the model itself while it has none (`size` null). */
interface Measured {
  size: { id: string; name: string } | null;
  measures: Measures;
}

/**
 * How large the model's bags are, for the store (task 11.5b, ADR 0081): a line for each size, or one for a
 * model that has none, opened by a tap as the price is. Production reads none of them, so they stand here
 * and not beside the sizes' names.
 */
export function StoreMeasures({ product, write }: StoreMeasuresProps) {
  const labelId = useId();
  const [outdated, setOutdated] = useState<string>();
  const measured: Measured[] =
    product.sizes.length === 0
      ? [{ size: null, measures: product.measures }]
      : product.sizes.map(({ id, name, measures }) => ({ size: { id, name }, measures }));

  return (
    <div role="group" aria-labelledby={labelId} className="flex flex-col gap-2 sm:flex-row">
      <span id={labelId} className="shrink-0 pt-1 text-sm text-muted sm:w-20">
        {t('measures.label')}
      </span>
      <div className="flex min-w-0 flex-1 flex-col gap-2">
        {outdated && <Notice tone="danger">{outdated}</Notice>}
        {measured.map((each) => (
          <MeasuredLine
            key={each.size?.id ?? 'model'}
            product={product}
            write={write}
            onOutdated={setOutdated}
            {...each}
          />
        ))}
      </div>
    </div>
  );
}

interface MeasuredLineProps extends StoreMeasuresProps, Measured {
  /** The model has sizes now, so this line, the model's own, is gone: the page says why, until a line is opened. */
  onOutdated: (message?: string) => void;
}

function MeasuredLine({ product, write, size, measures, onOutdated }: MeasuredLineProps) {
  const [open, setOpen] = useState(false);
  const line = useRef<HTMLButtonElement>(null);
  const text = measuresText(measures);
  const change = size ? t('measures.changeSize', { size: size.name }) : t('measures.change', { name: product.name });

  return (
    <div className="flex flex-col gap-3">
      <button
        ref={line}
        type="button"
        onClick={() => {
          onOutdated(undefined);
          setOpen(true);
        }}
        title={change}
        aria-expanded={open}
        className="-my-0.5 -ms-2 flex flex-wrap gap-x-3 self-start rounded-md px-2 py-1 text-start hover:bg-fill focus-visible:outline-2 focus-visible:outline-brand sm:ms-0"
      >
        {size && <span className="font-medium text-ink">{size.name}</span>}
        {text ? <span className="text-ink">{text}</span> : <span className="text-muted">{t('measures.none')}</span>}
        <span className="sr-only">{change}</span>
      </button>

      {open && (
        <MeasuresForm
          product={product}
          write={write}
          size={size}
          measures={measures}
          line={line}
          onClose={() => setOpen(false)}
          onOutdated={onOutdated}
        />
      )}
    </div>
  );
}

interface MeasuresFormProps extends MeasuredLineProps {
  /** The line that opened it, which gets the focus back when the form closes. */
  line: RefObject<HTMLButtonElement | null>;
  onClose: () => void;
}

/** The four together, since they are read off one bag at one time; one emptied is taken off. */
function MeasuresForm({ product, write, size, measures, line, onClose, onOutdated }: MeasuresFormProps) {
  const queryClient = useQueryClient();
  const headingId = useId();
  const [typed, setTyped] = useState(() => typedFrom(measures));
  const [errors, setErrors] = useState<MeasureErrors>({});
  const [refused, setRefused] = useState<string>();
  const [busy, setBusy] = useState(false);

  async function save(event: FormEvent) {
    event.preventDefault();
    const read = readMeasures(typed);
    setRefused(undefined);
    setErrors(read.errors ?? {});
    if (read.errors) {
      return;
    }

    if (sameMeasures(read.measures, measures)) {
      onClose();
      return;
    }

    setBusy(true);
    try {
      await write(() => productsApi.setMeasures(product.id, size?.id ?? null, read.measures));
      onClose();
    } catch (error) {
      setBusy(false);
      const problem = toProblem(error);
      if (problem.code === 'catalog.measures_of_each_size') {
        // The model got its first size meanwhile: this line gives way to the sizes', where it is typed again.
        onOutdated(errorMessage(problem.code));
        await queryClient.invalidateQueries({ queryKey: productKey(product.id) });
        return;
      }

      const fields: MeasureErrors = {};
      for (const name of measureNames) {
        if (fieldCode(problem, name)) {
          fields[name] = refusalMessage(error, name);
        }
      }

      setErrors(fields);
      if (Object.keys(fields).length === 0) {
        setRefused(refusalMessage(error));
      }
    }
  }

  function onKeyDown(event: KeyboardEvent<HTMLFormElement>) {
    if (event.key === 'Escape' && !busy) {
      event.preventDefault();
      onClose();
    }
  }

  return (
    <InsetForm labelledBy={headingId} onSubmit={save} onKeyDown={onKeyDown} returnFocus={line}>
      <h3 id={headingId} className="font-bold">
        {size
          ? t('measures.form.titleSize', { name: product.name, size: size.name })
          : t('measures.form.title', { name: product.name })}
      </h3>
      <p className="-mt-2 text-sm text-muted">{t('measures.form.hint')}</p>

      <div className="grid grid-cols-2 items-start gap-3 sm:grid-cols-4">
        {measureNames.map((name, index) => (
          <TextField
            key={name}
            label={t(measureLabels[name])}
            inputMode="numeric"
            autoComplete="off"
            autoFocus={index === 0}
            value={toPersianDigits(typed[name])}
            onChange={(event) => {
              setTyped((before) => ({ ...before, [name]: typedMeasure(event.target.value) }));
              setErrors((before) => ({ ...before, [name]: undefined }));
            }}
            error={errors[name]}
            disabled={busy}
            className="w-full"
          />
        ))}
      </div>

      {refused && <Notice tone="danger">{refused}</Notice>}

      <div className="flex flex-wrap gap-3">
        <Button type="submit" busy={busy}>
          {t('measures.form.save')}
        </Button>
        <Button variant="secondary" onClick={onClose} disabled={busy}>
          {t('measures.form.cancel')}
        </Button>
      </div>
    </InsetForm>
  );
}
