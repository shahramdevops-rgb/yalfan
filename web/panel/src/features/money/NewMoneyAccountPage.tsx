import { useQueryClient } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router';
import { toProblem } from '@yalfan/shared/api/problem';
import { Button } from '@yalfan/shared/ui/Button';
import { FormCard } from '@yalfan/shared/ui/Card';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { Notice } from '@yalfan/shared/ui/Notice';
import { TextField } from '@yalfan/shared/ui/TextField';
import { NotFoundPage } from '../../app/NotFoundPage';
import { errorMessage, t } from '../../shared/i18n/fa';
import { AmountField } from '../../shared/ui/AmountField';
import { Field, FormActions, FormFields } from '../../shared/ui/Form';
import { PageHeader } from '../../shared/ui/PageHeader';
import { toast } from '../../shared/ui/toasts';
import { useSession } from '../auth/useSession';
import { KindChips } from './KindChips';
import { maySeeMoney, moneyAccountAddress, moneyAddress, nameMaxLength, refusedAt, type MoneyField } from './money';
import { moneyApi, moneyListKey, type MoneyAccountKind } from './moneyApi';

/**
 * A new account of the workshop's own (task 7.1b, ADR 0093): its name, a bank or the cash, and what is in it now. That
 * is always asked and never filled in, 0 for an empty one: forgotten, the number would never be the bank's, and nothing
 * would say why.
 */
export function NewMoneyAccountPage() {
  const session = useSession();
  if (!maySeeMoney(session.status === 'signedIn' ? session.user.role : undefined)) {
    return <NotFoundPage />;
  }

  return <NewAccount />;
}

function NewAccount() {
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [name, setName] = useState('');
  const [kind, setKind] = useState<MoneyAccountKind | null>(null);
  const [opening, setOpening] = useState('');
  const [errors, setErrors] = useState<Partial<Record<MoneyField, string>>>({});
  const [saving, setSaving] = useState(false);

  const clear = (field: MoneyField) => setErrors((before) => ({ ...before, [field]: undefined, form: undefined }));

  async function submit(event: FormEvent) {
    event.preventDefault();
    const found = {
      name: name.trim() === '' ? errorMessage('money_account.name_required') : undefined,
      kind: kind === null ? t('newMoneyAccount.kindMissing') : undefined,
      openingBalance: opening === '' ? t('newMoneyAccount.openingMissing') : undefined,
    };
    setErrors(found);
    if (kind === null || found.name || found.openingBalance) {
      return;
    }

    setSaving(true);
    try {
      const created = await moneyApi.create({ name: name.trim(), kind, openingBalance: Number(opening) });
      void queryClient.invalidateQueries({ queryKey: moneyListKey });
      toast(t('newMoneyAccount.saved', { name: created.name }));
      // In place of the form, so the back button does not return to it filled in.
      void navigate(moneyAccountAddress(created.id), { replace: true });
    } catch (refused) {
      const { field, code } = refusedAt(toProblem(refused));
      setErrors({ [field]: errorMessage(code) });
      setSaving(false);
    }
  }

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader title={t('newMoneyAccount.title')} back={{ to: moneyAddress, label: t('moneyAccounts.back') }} />

      <FormCard onSubmit={submit} gap={8}>
        <FormFields>
          <TextField
            label={t('newMoneyAccount.name')}
            hint={t('newMoneyAccount.nameHint')}
            value={name}
            onChange={(event) => {
              setName(event.target.value);
              clear('name');
            }}
            error={errors.name}
            maxLength={nameMaxLength}
            autoComplete="off"
            autoFocus
          />
          <Field label={t('moneyKind.label')}>
            <KindChips
              kind={kind}
              onPick={(picked) => {
                setKind(picked);
                clear('kind');
              }}
            />
            {errors.kind && <FieldError>{errors.kind}</FieldError>}
          </Field>
          <div className="flex flex-col gap-1.5">
            <AmountField
              label={t('newMoneyAccount.opening')}
              value={opening}
              onChange={(next) => {
                setOpening(next);
                clear('openingBalance');
              }}
              error={errors.openingBalance}
            />
            <p className="text-sm text-muted">{t('newMoneyAccount.openingHint')}</p>
            {/* Recorded once the account is there, such a payment is taken from this number (ADR 0093 point 28). */}
            {kind === 'bank' && <p className="text-sm text-body">{t('newMoneyAccount.openingPaid')}</p>}
          </div>
        </FormFields>

        <FormActions>
          {errors.form && <Notice tone="danger">{errors.form}</Notice>}
          <Button type="submit" busy={saving} className="self-start">
            {t('newMoneyAccount.save')}
          </Button>
        </FormActions>
      </FormCard>
    </div>
  );
}
