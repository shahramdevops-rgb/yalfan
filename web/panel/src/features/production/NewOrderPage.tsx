import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useRef, useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router';
import { toProblem } from '../../shared/api/problem';
import { refusalMessage } from '../../shared/api/refusal';
import { dayInTehran, formatWeekdayDay } from '../../shared/format/dates';
import { toPersianDigits } from '../../shared/format/digits';
import { t } from '../../shared/i18n/fa';
import { Button } from '../../shared/ui/Button';
import { FormCard } from '../../shared/ui/Card';
import { FormActions, FormFields } from '../../shared/ui/Form';
import { TextLink } from '../../shared/ui/Links';
import { Notice } from '../../shared/ui/Notice';
import { PageHeader } from '../../shared/ui/PageHeader';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { SearchPicker, type PickerItem } from '../../shared/ui/SearchPicker';
import { productInUseSearchKey, productKey, productsApi } from '../catalog/productsApi';
import { DueDaysField, OrderBags } from './OrderFields';
import { bagGroups, dueFromDays, modelTitle, orderLines, tooMany, type Pieces } from './orderForm';
import { orderKey, orderSearchesKey, ordersApi } from './ordersApi';

const digits = (value: number) => toPersianDigits(String(value));

/** How long typing must pause before the models are searched, as for a list's search box. */
const typingPause = 300;

const noBagsOnOrder: ReadonlySet<string> = new Set();

interface Errors {
  model?: string;
  bags?: string;
  days?: string;
  form?: string;
}

/** The text once typing has paused, so a slow line is not sent every letter. */
function useSettled(text: string): string {
  const [settled, setSettled] = useState(text);
  useEffect(() => {
    const timer = setTimeout(() => setSettled(text), typingPause);
    return () => clearTimeout(timer);
  }, [text]);
  return settled;
}

/**
 * A new production order in one form, from the keyboard alone (ADR 0031): the model picked by
 * typing a few letters of its name or its number, the pieces of each of its bags in use, and the
 * due date typed as days (ADR 0034). The models are searched on the server, since the workshop has
 * many; the switched-off ones are not offered.
 */
export function NewOrderPage() {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const today = dayInTehran();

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
  const [days, setDays] = useState('');
  const [errors, setErrors] = useState<Errors>({});
  const [saving, setSaving] = useState(false);

  const groups = product.data && model ? bagGroups(product.data.variants, product.data.isActive, noBagsOnOrder) : [];
  const bagIds = groups.flatMap((group) => group.bags.map((bag) => bag.id));
  const lines = orderLines(pieces, bagIds);
  const over = new Set(tooMany(pieces));
  const due = dueFromDays(days, today);

  // Once a model is picked and its bags are drawn, the focus goes on to the first bag's box, so
  // the next Enter does not land on «عوض کردن» (decided 1405/09/08 with 2.1b's plan).
  const bagsBox = useRef<HTMLDivElement>(null);
  const focusBags = useRef(false);
  useEffect(() => {
    if (focusBags.current && product.data) {
      focusBags.current = false;
      bagsBox.current?.querySelector('input')?.focus();
    }
  }, [product.data]);

  const items: PickerItem[] = (models.data?.items ?? []).map((item) => ({
    id: item.id,
    title: modelTitle(item),
    detail: t('models.bagCount', { count: digits(item.variantCount) }),
  }));

  function pickModel(item: PickerItem | null) {
    setModel(item);
    setPieces({});
    setQuery('');
    setErrors((before) => ({ ...before, model: undefined, bags: undefined }));
    focusBags.current = item !== null;
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    const found: Errors = {};
    if (!model) {
      found.model = t('order.modelMissing');
    } else if (lines.length === 0) {
      found.bags = t('order.bagsMissing');
    }

    if (due.kind === 'outOfRange') {
      found.days = t('order.dueRange');
    }

    setErrors(found);
    if (!model || Object.keys(found).length > 0 || over.size > 0) {
      return;
    }

    setSaving(true);
    try {
      const opened = await ordersApi.open(model.id, { lines, dueOn: due.kind === 'day' ? due.day : null });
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
          <div ref={bagsBox}>
            {product.isPending && <ListSkeleton rows={3} />}
            {product.isError && <LoadError error={product.error} onRetry={() => void product.refetch()} />}
            {product.data &&
              (groups.length === 0 ? (
                <div className="flex flex-col items-start gap-2">
                  <Notice tone="warning">{t('order.noBagsInUse')}</Notice>
                  <TextLink to={`/models/${model.id}`}>{t('order.toModel')}</TextLink>
                </div>
              ) : (
                <OrderBags
                  groups={groups}
                  modelIsActive={product.data.isActive}
                  pieces={pieces}
                  onChange={(next) => {
                    setPieces(next);
                    setErrors((before) => ({ ...before, bags: undefined }));
                  }}
                  tooMany={over}
                  error={errors.bags}
                />
              ))}
          </div>
        )}

        <FormFields>
          <DueDaysField
            days={days}
            onChange={setDays}
            hint={
              due.kind === 'day'
                ? t('order.dueOn', { date: formatWeekdayDay(due.day) })
                : due.kind === 'none'
                  ? t('order.dueOptional')
                  : t('order.dueRange')
            }
            error={errors.days}
          />
        </FormFields>

        <FormActions>
          <p className="text-sm text-body" aria-live="polite">
            {lines.length === 0
              ? t('order.noneYet')
              : t('order.total', {
                  pieces: digits(lines.reduce((sum, line) => sum + line.quantity, 0)),
                  bags: digits(lines.length),
                })}
          </p>
          {errors.form && <Notice tone="danger">{errors.form}</Notice>}
          <Button type="submit" busy={saving} className="self-start">
            {t('order.open')}
          </Button>
        </FormActions>
      </FormCard>
    </div>
  );
}

/** Where the API's refusal of a new order belongs: the model, the bags, the days, or the whole form. */
function refusedFields(error: unknown): Errors {
  const { code, errors } = toProblem(error);
  if (code.startsWith('production.product_') || errors?.some((each) => each.field === 'productId')) {
    return { model: refusalMessage(error, 'productId') };
  }

  if (code === 'production.due_date_past') {
    return { days: refusalMessage(error) };
  }

  if (code.startsWith('production.order_') || errors?.some((each) => each.field.startsWith('lines'))) {
    return { bags: refusalMessage(error, errors?.find((each) => each.field.startsWith('lines'))?.field) };
  }

  return { form: refusalMessage(error) };
}
