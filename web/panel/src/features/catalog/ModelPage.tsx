import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useId, useState } from 'react';
import { useParams } from 'react-router';
import { fieldCode, toProblem } from '@yalfan/shared/api/problem';
import { attempt, refusalMessage } from '../../shared/api/refusal';
import { useSerialWrites, type Write } from '../../shared/api/serialWrites';
import { toPersianDigits } from '@yalfan/shared/format/digits';
import { t } from '../../shared/i18n/fa';
import { AddNameForm } from '../../shared/ui/AddNameForm';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { Field } from '../../shared/ui/Form';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { InlineName } from '../../shared/ui/InlineName';
import { NameList } from '../../shared/ui/NameList';
import { Notice } from '@yalfan/shared/ui/Notice';
import { PageHeader } from '../../shared/ui/PageHeader';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { moveItem } from '../../shared/ui/sortable';
import { Switch } from '../../shared/ui/Switch';
import { HistoryLink } from '../history/HistoryLink';
import { PartsSection } from '../production/PartsSection';
import { catalogListKey, catalogLists } from './catalogListsApi';
import { CategorySelect } from './CategorySelect';
import {
  productKey,
  productSearchesKey,
  productsApi,
  profileChange,
  type ProductDetails,
  type ProductProfile,
} from './productsApi';
import { StoreSection } from './StoreSection';

/** Sends one change of the model, in turn with the page's other changes (ADR 0025). */
type ModelWrite = Write<ProductDetails>;

const ignore = () => undefined;

const digits = (value: number) => toPersianDigits(String(value));

/** The longest size name the API takes (ProductSize.NameMaxLength). */
const sizeMaxLength = 30;

/**
 * One model: its number, which never changes; its name, category and description, each saved as
 * soon as it is changed, with no save button (decided 1405/09/03); its switch; its parts, outside and
 * inside, with each outside part's piece rate on its row (ADR 0033), right under the name, because they
 * are what a new model still lacks when the operator lands here (ADR 0024); its sizes, renamed in place
 * and dragged into order (ADR 0023); and what the store shows of it, its switch and its photos (ADR
 * 0067). Nothing of a fabric or colour but there (ADR 0082).
 */
export function ModelPage() {
  const { id = '' } = useParams();
  const queryClient = useQueryClient();
  const key = productKey(id);
  const product = useQuery({ queryKey: key, queryFn: () => productsApi.get(id) });
  // One change after another, each from the last answer: leaving the description by choosing a
  // category starts two saves in one gesture, and each sends the name, description and category.
  // Every answer also refreshes the model lists on their next look.
  const write: ModelWrite = useSerialWrites<ProductDetails>(key, () => {
    void queryClient.invalidateQueries({ queryKey: productSearchesKey });
  });

  if (product.isPending) {
    return <ListSkeleton rows={6} />;
  }

  if (product.isError) {
    const missing = toProblem(product.error).code === 'catalog.product_not_found';
    return (
      <div className="flex max-w-3xl flex-col gap-4">
        <PageHeader back={back} />
        {missing ? (
          <p className="text-body">{t('model.notFound')}</p>
        ) : (
          <LoadError error={product.error} onRetry={() => void product.refetch()} />
        )}
      </div>
    );
  }

  const model = product.data;
  // Keyed by the model, so a form open for one model never carry over to another
  // when the page goes from model to model without leaving.
  return (
    <div key={model.id} className="flex max-w-3xl flex-col gap-6">
      <PageHeader back={back} actions={<HistoryLink kind="models" id={model.id} />} />
      <Profile product={model} write={write} />
      <PartsSection productId={model.id} productIsActive={model.isActive} />
      <Sizes product={model} write={write} />
      <StoreSection product={model} write={write} />
    </div>
  );
}

const back = { to: '/models', label: t('models.back') };

function Profile({ product, write }: { product: ProductDetails; write: ModelWrite }) {
  const categories = useQuery({ queryKey: catalogListKey('categories'), queryFn: catalogLists.categories.list });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string>();

  async function run(send: () => Promise<ProductDetails>) {
    setBusy(true);
    setError(await attempt(send, ignore));
    setBusy(false);
  }

  // The profile as the last change left it, not as this render saw it.
  const update = (change: Partial<ProductProfile>) => write(profileChange(change));
  const save = (change: Partial<ProductProfile>, field: string) => attempt(() => update(change), ignore, field);

  return (
    <Card>
      <div className="flex items-start gap-4">
        <div className="shrink-0 text-center">
          <p className="text-xs text-muted">{t('model.number')}</p>
          <p className={`text-3xl font-bold ${product.isActive ? 'text-brand-strong' : 'text-faint'}`}>
            {digits(product.number)}
          </p>
        </div>
        <div className="flex min-w-0 flex-1 flex-col gap-1 pt-3">
          <InlineName
            large
            heading
            value={product.name}
            muted={!product.isActive}
            onSave={(name) => save({ name }, 'name')}
          />
        </div>
        <div className="flex shrink-0 flex-col items-center gap-1 pt-1">
          <span className="text-xs text-muted">{t('list.columnActive')}</span>
          <Switch
            checked={product.isActive}
            onChange={(isActive) => void run(() => write(() => productsApi.setActive(product.id, isActive)))}
            label={t('model.activeLabel', { name: product.name })}
            disabled={busy}
          />
        </div>
      </div>

      {!product.isActive && <Notice tone="warning">{t('model.inactiveNote')}</Notice>}

      {categories.data && (
        <CategorySelect
          categories={categories.data}
          value={product.category?.id ?? null}
          disabled={busy}
          onChange={(categoryId) => void run(() => update({ categoryId }))}
        />
      )}

      <Field label={t('model.description')}>
        <InlineName
          multiline
          allowEmpty
          maxLength={1000}
          value={product.description ?? ''}
          label={t('model.description')}
          placeholder={t('model.descriptionEmpty')}
          onSave={(description) => save({ description: description || null }, 'description')}
        />
      </Field>

      {error && <FieldError>{error}</FieldError>}
    </Card>
  );
}

function Sizes({ product, write }: { product: ProductDetails; write: ModelWrite }) {
  const queryClient = useQueryClient();
  const headingId = useId();
  const key = productKey(product.id);
  const [moving, setMoving] = useState(false);
  const [moveError, setMoveError] = useState<string>();

  // Shown in the new order at once; put back if the API refuses it (as the stages, ADR 0022).
  async function move(from: number, to: number) {
    await queryClient.cancelQueries({ queryKey: key });
    const before = queryClient.getQueryData<ProductDetails>(key);
    if (!before) {
      return;
    }

    const sizes = moveItem(before.sizes, from, to);
    queryClient.setQueryData(key, { ...before, sizes });
    setMoving(true);
    setMoveError(undefined);

    try {
      await write(() =>
        productsApi.reorderSizes(
          product.id,
          sizes.map((size) => size.id),
        ),
      );
    } catch (error) {
      // Only the order goes back: whatever another change saved meanwhile stays on the page.
      const order = before.sizes.map((size) => size.id);
      const place = (sizeId: string) => (order.includes(sizeId) ? order.indexOf(sizeId) : order.length);
      queryClient.setQueryData<ProductDetails>(
        key,
        (current) => current && { ...current, sizes: [...current.sizes].sort((a, b) => place(a.id) - place(b.id)) },
      );
      setMoveError(refusalMessage(error, 'sizeIds'));

      // Another user changed the sizes meanwhile: bring the model again, to be dragged again.
      const problem = toProblem(error);
      if ((fieldCode(problem, 'sizeIds') ?? problem.code) === 'catalog.size_order_outdated') {
        void queryClient.invalidateQueries({ queryKey: key });
      }
    } finally {
      setMoving(false);
    }
  }

  const hasSizes = product.sizes.length > 0;

  return (
    <Card labelledBy={headingId}>
      <CardHeader id={headingId} title={t('model.sizes')} hint={hasSizes ? t('model.sizesHint') : undefined} />

      {hasSizes ? (
        <NameList
          items={product.sizes.map((size) => ({ ...size, isActive: true }))}
          onRename={(sizeId, name) =>
            attempt(() => write(() => productsApi.renameSize(product.id, sizeId, name)), ignore, 'name')
          }
          onMove={product.sizes.length > 1 ? (from, to) => void move(from, to) : undefined}
          moving={moving}
          emptyText=""
        />
      ) : (
        <p className="text-muted">{t('model.noSizes')}</p>
      )}

      {moveError && <Notice tone="danger">{moveError}</Notice>}

      {product.isActive ? (
        <AddNameForm
          label={t('model.addSize')}
          hint={hasSizes ? undefined : t('model.firstSizeHint')}
          maxLength={sizeMaxLength}
          onAdd={(name) => attempt(() => write(() => productsApi.addSize(product.id, name)), ignore, 'name')}
        />
      ) : (
        <p className="text-sm text-muted">{t('model.inactiveNoAdd')}</p>
      )}
    </Card>
  );
}
