import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query';
import { useLayoutEffect, useRef, useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router';
import { toProblem } from '@yalfan/shared/api/problem';
import { refusalMessage } from '../../shared/api/refusal';
import { t } from '../../shared/i18n/fa';
import { Button } from '@yalfan/shared/ui/Button';
import { FormCard } from '@yalfan/shared/ui/Card';
import { FormActions, FormFields } from '../../shared/ui/Form';
import { Notice } from '@yalfan/shared/ui/Notice';
import { PageHeader } from '../../shared/ui/PageHeader';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { SearchPicker, type PickerItem } from '../../shared/ui/SearchPicker';
import { useSettled } from '../../shared/ui/useSettled';
import { productInUseSearchKey, productKey, productsApi } from '../catalog/productsApi';
import { OrderPieces, OrderTotal } from './OrderFields';
import { modelTitle, orderLines, sizeBoxes, tooMany, type Pieces } from './orderForm';
import { isAboutPieces, orderKey, orderSearchesKey, ordersApi } from './ordersApi';

interface Errors {
  model?: string;
  pieces?: string;
  form?: string;
}

/**
 * A new production order in one form, from the keyboard alone (ADR 0031): the model picked by
 * typing a few letters of its name or its number, and how many of it, for each of its sizes when it
 * has sizes (ADR 0034, ADR 0080). The models are searched on the server, since the workshop has many;
 * the switched-off ones are not offered.
 */
export function NewOrderPage() {
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  const [query, setQuery] = useState('');
  const search = useSettled(query.trim());
  // Only the models in use, filtered by the API before the paging, so none hides behind a
  // switched-off one on the first page (found by the review of 2.1b).
  const models = useQuery({
    queryKey: productInUseSearchKey(search),
    queryFn: () => productsApi.searchInUse(search),
    placeholderData: keepPreviousData,
  });
  // The list on screen is still for older letters while typing pauses or the answer is on its way:
  // Enter then picks nothing, or it would pick from the old list (found by the review of 2.1b).
  const settling = query.trim() !== search || models.isPending || models.isPlaceholderData;

  const [model, setModel] = useState<PickerItem | null>(null);
  const product = useQuery({
    queryKey: productKey(model?.id ?? ''),
    queryFn: () => productsApi.get(model?.id ?? ''),
    enabled: model !== null,
  });

  const [pieces, setPieces] = useState<Pieces>({});
  const [errors, setErrors] = useState<Errors>({});
  const [saving, setSaving] = useState(false);

  const boxes = product.data && model ? sizeBoxes(product.data) : [];
  const lines = orderLines(pieces, boxes);
  const over = new Set(tooMany(pieces));

  // Once a model is picked and its boxes are drawn, the focus goes on to the first, so the next
  // Enter does not land on «عوض کردن» (decided 1405/09/08 with 2.1b's plan).
  const piecesBox = useRef<HTMLDivElement>(null);
  const focusPieces = useRef(false);
  useLayoutEffect(() => {
    if (focusPieces.current && product.data) {
      focusPieces.current = false;
      piecesBox.current?.querySelector('input')?.focus();
    }
  }, [product.data]);

  const items: PickerItem[] = (models.data?.items ?? []).map((item) => ({
    id: item.id,
    title: modelTitle(item),
  }));

  function pickModel(item: PickerItem | null) {
    setModel(item);
    setPieces({});
    setQuery('');
    setErrors((before) => ({ ...before, model: undefined, pieces: undefined }));
    focusPieces.current = item !== null;
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    const found: Errors = {};
    if (!model) {
      found.model = t('order.modelMissing');
    } else if (lines.length === 0) {
      found.pieces = t('order.piecesMissing');
    }

    setErrors(found);
    if (!model || Object.keys(found).length > 0 || over.size > 0) {
      return;
    }

    setSaving(true);
    try {
      const opened = await ordersApi.open(model.id, { lines });
      queryClient.setQueryData(orderKey(opened.id), opened);
      void queryClient.invalidateQueries({ queryKey: orderSearchesKey });
      void navigate(`/orders/${opened.id}`, { replace: true });
    } catch (error) {
      setErrors(refusedFields(error));
      setSaving(false);
    }
  }

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader title={t('order.newTitle')} back={{ to: '/orders', label: t('orders.back') }} />

      <FormCard onSubmit={submit} gap={8}>
        <FormFields>
          <SearchPicker
            label={t('order.model')}
            query={query}
            onQueryChange={setQuery}
            items={items}
            chosen={model}
            onPick={pickModel}
            emptyText={search ? t('order.modelNotFound', { search }) : t('order.noModels')}
            loading={settling}
            hint={t('order.modelHint')}
            error={errors.model}
            autoFocus
          />
        </FormFields>

        {model && (
          <div ref={piecesBox}>
            {product.isPending && <ListSkeleton rows={3} />}
            {product.isError && <LoadError error={product.error} onRetry={() => void product.refetch()} />}
            {product.data && (
              <OrderPieces
                boxes={boxes}
                pieces={pieces}
                onChange={(next) => {
                  setPieces(next);
                  setErrors((before) => ({ ...before, pieces: undefined }));
                }}
                tooMany={over}
                error={errors.pieces}
              />
            )}
          </div>
        )}

        <FormActions>
          {boxes.length > 1 && <OrderTotal lines={lines} />}
          {errors.form && <Notice tone="danger">{errors.form}</Notice>}
          <Button type="submit" busy={saving} className="self-start">
            {t('order.open')}
          </Button>
        </FormActions>
      </FormCard>
    </div>
  );
}

/** Where the API's refusal of a new order belongs: the model, the pieces, or the whole form. */
function refusedFields(error: unknown): Errors {
  const { code, errors } = toProblem(error);
  if (code.startsWith('production.product_') || errors?.some((each) => each.field === 'productId')) {
    return { model: refusalMessage(error, 'productId') };
  }

  if (isAboutPieces(code, errors)) {
    return { pieces: refusalMessage(error, errors?.find((each) => each.field.startsWith('lines'))?.field) };
  }

  return { form: refusalMessage(error) };
}
