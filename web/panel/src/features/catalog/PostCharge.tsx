import { useQueryClient } from '@tanstack/react-query';
import { useId, useRef, useState, type FormEvent, type KeyboardEvent, type RefObject } from 'react';
import { fieldCode, toProblem } from '@yalfan/shared/api/problem';
import { Button } from '@yalfan/shared/ui/Button';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { Money } from '@yalfan/shared/ui/Money';
import { Notice } from '@yalfan/shared/ui/Notice';
import { refusalMessage } from '../../shared/api/refusal';
import type { Write } from '../../shared/api/serialWrites';
import { errorMessage, t } from '../../shared/i18n/fa';
import { AmountField } from '../../shared/ui/AmountField';
import { InsetForm } from '../../shared/ui/Form';
import { mistypedAmount } from '../production/rates';
import { storePageApi, storePageKey, type PostChargeDetails, type StorePageDetails } from './storePageApi';

interface PostChargeProps {
  post: PostChargeDetails;
  write: Write<StorePageDetails>;
}

/**
 * What the post costs a buyer of the store (task 12.2, ADR 0100): the amount and the purchase it is free from, once for every
 * order. The store writes its own sentence of them under the text on delivery and puts them on each order, so they are
 * typed here and in no text. A tap opens the two fields.
 */
export function PostCharge({ post, write }: PostChargeProps) {
  const headingId = useId();
  const [open, setOpen] = useState(false);
  const line = useRef<HTMLButtonElement>(null);
  return (
    <Card labelledBy={headingId}>
      <CardHeader id={headingId} title={t('postCharge.title')} hint={t('postCharge.hint')} />
      <div className="flex flex-col gap-3">
        <button
          ref={line}
          type="button"
          onClick={() => setOpen(true)}
          title={t('postCharge.change')}
          aria-expanded={open}
          className="-mx-2 grid gap-x-10 gap-y-3 rounded-md px-2 py-1.5 text-start hover:bg-fill focus-visible:outline-2 focus-visible:outline-brand sm:grid-cols-[auto_auto_1fr]"
        >
          <span className="flex flex-col">
            <span className="text-sm text-muted">{t('postCharge.price')}</span>
            <Money amount={post.price} />
          </span>
          <span className="flex flex-col">
            <span className="text-sm text-muted">{t('postCharge.freeFrom')}</span>
            {post.freeFrom === null ? (
              <span className="text-body">{t('postCharge.neverFree')}</span>
            ) : (
              <Money amount={post.freeFrom} />
            )}
          </span>
        </button>
        {open && <PostChargeForm post={post} write={write} line={line} onClose={() => setOpen(false)} />}
      </div>
    </Card>
  );
}

const fields = ['price', 'freeFrom'] as const;
type Field = (typeof fields)[number];

interface PostChargeFormProps extends PostChargeProps {
  /** The two amounts, which get the focus back when the form closes. */
  line: RefObject<HTMLButtonElement | null>;
  onClose: () => void;
}

function PostChargeForm({ post, write, line, onClose }: PostChargeFormProps) {
  const queryClient = useQueryClient();
  const headingId = useId();
  // As they were when the form opened, with their revision: the API refuses a save over another's (Q.13).
  const [shown, setShown] = useState(post);
  const [typed, setTyped] = useState<Record<Field, string>>({
    price: String(post.price),
    freeFrom: post.freeFrom === null ? '' : String(post.freeFrom),
  });
  const [errors, setErrors] = useState<Partial<Record<Field, string>>>({});
  const [refused, setRefused] = useState<string>();
  const [busy, setBusy] = useState(false);

  async function save(event: FormEvent) {
    event.preventDefault();
    setRefused(undefined);
    const price = Number(typed.price);
    const freeFrom = typed.freeFrom === '' ? null : Number(typed.freeFrom);
    const wrong = {
      ...(price === 0 && { price: t('postCharge.form.priceMissing') }),
      ...(freeFrom === 0 && { freeFrom: t('postCharge.form.freeFromZero') }),
    };
    setErrors(wrong);
    if (Object.keys(wrong).length > 0) {
      return;
    }
    if (price === shown.price && freeFrom === shown.freeFrom && post.revision === shown.revision) {
      onClose();
      return;
    }

    setBusy(true);
    try {
      await write(() => storePageApi.setPost({ price, freeFrom, revision: shown.revision }));
      onClose();
    } catch (error) {
      const problem = toProblem(error);
      if (problem.code === 'sales.post_charge_changed') {
        // The amounts as they are now come up above the form; what was typed stays, to be saved again or not.
        await queryClient.invalidateQueries({ queryKey: storePageKey });
        setShown(queryClient.getQueryData<StorePageDetails>(storePageKey)?.post ?? shown);
      }
      setBusy(false);
      const boxes = fields.flatMap((field) => {
        const code = fieldCode(problem, field);
        return code ? [[field, errorMessage(code)] as const] : [];
      });
      setErrors(Object.fromEntries(boxes));
      if (boxes.length === 0) {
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
        {t('postCharge.change')}
      </h3>
      <p className="-mt-2 text-sm text-muted">{t('postCharge.form.hint')}</p>

      {fields.map((field) => {
        const before = shown[field];
        // A zero too many, or Toman typed into the Rial field, would stand before every buyer (ADR 0031).
        const mistyped = before !== null && typed[field] !== '' ? mistypedAmount(Number(typed[field]), before) : null;
        return (
          <div key={field} className="flex flex-col gap-2">
            <AmountField
              label={t(`postCharge.${field}`)}
              value={typed[field]}
              onChange={(digits) => {
                setTyped((all) => ({ ...all, [field]: digits }));
                setErrors((all) => ({ ...all, [field]: undefined }));
              }}
              error={errors[field]}
              autoFocus={field === 'price'}
              disabled={busy}
            />
            {/* Always present, so a screen reader hears the warning when it appears. */}
            <div aria-live="polite">
              {mistyped && (
                <Notice tone="warning">
                  {t(mistyped === 'higher' ? 'rates.form.muchHigher' : 'rates.form.muchLower', {
                    rate: t('postCharge.form.today'),
                  })}
                </Notice>
              )}
            </div>
          </div>
        );
      })}

      {refused && <Notice tone="danger">{refused}</Notice>}

      <div className="flex flex-wrap gap-3">
        <Button type="submit" busy={busy}>
          {t('postCharge.form.save')}
        </Button>
        <Button variant="secondary" onClick={onClose} disabled={busy}>
          {t('postCharge.form.cancel')}
        </Button>
      </div>
    </InsetForm>
  );
}
