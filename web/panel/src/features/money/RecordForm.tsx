import { useId, useLayoutEffect, useRef, useState, type FormEvent } from 'react';
import type { RialAmount } from '@yalfan/shared/format/money';
import { dayInTehran } from '@yalfan/shared/format/dates';
import { toJalali } from '@yalfan/shared/format/jalali';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { TextField } from '@yalfan/shared/ui/TextField';
import { errorMessage, t } from '../../shared/i18n/fa';
import { AmountField } from '../../shared/ui/AmountField';
import { Chip } from '../../shared/ui/Chip';
import { Field } from '../../shared/ui/Form';
import { JalaliDateField } from '../../shared/ui/JalaliDateField';
import { AccountBalance } from './AccountBalance';
import { inOrder, needsWords, type ExpenseCategory } from './categories';
import { CategoryChips } from './CategoryChips';
import { balanceWith, dayProblem, earliestDay, isBelowZero, oneSided, reasonMaxLength, type RecordKind } from './money';
import { moneyApi, type MoneyAccount } from './moneyApi';
import { MoneyForm } from './MoneyForm';
import { useMoneySave, type MoneyFormProps } from './useMoneySave';

interface RecordFormProps extends MoneyFormProps {
  /** The workshop's other accounts; money can be moved to those in use. */
  others: readonly MoneyAccount[];
  /** What money that goes out can be for; those in use are offered. */
  categories: readonly ExpenseCategory[];
}

/**
 * «ثبت پول» (task 7.1b, ADR 0093): money that came in, that went out, or that went to another of the workshop's
 * accounts. What happened is asked first, with nothing chosen, and the rest follows it: a direction chosen beforehand
 * would be saved by habit, and be wrong by twice the amount. What it went on is asked next, for the same reason (task
 * 7.3, ADR 0096). What will be in the account is said as it is typed.
 */
export function RecordForm({ others, categories, ...props }: RecordFormProps) {
  const { account, revision, busy } = props;
  const titleId = useId();
  const today = dayInTehran();
  const [kind, setKind] = useState<RecordKind | null>(null);
  const [amount, setAmount] = useState('');
  const [occurredOn, setOccurredOn] = useState(today);
  // Kept apart for each question they answer: «فروش ده کیف», typed before it was seen that the money went out, is not left
  // in the optional box of the rent, and is there again when «پول آمد» is.
  const [reasons, setReasons] = useState({ in: '', other: '', more: '' });
  const [categoryId, setCategoryId] = useState<string | null>(null);
  const inUse = others.filter((other) => other.isActive);
  // With one other account there is nothing to choose; it shows as chosen.
  const [toId, setToId] = useState<string | null>(inUse.length === 1 ? inUse[0]!.id : null);
  const { errors, setErrors, clear, save } = useMoneySave(props);

  // The first thing asked takes the focus as the form is drawn; once it is answered, the amount does.
  const chips = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => chips.current?.querySelector('button')?.focus(), []);

  const category = kind === 'out' ? categories.find((each) => each.id === categoryId) : undefined;
  // Nothing more is asked of money that went out until it is said what for, or that would be left to the end and typed
  // under an amount for something else.
  const ready = kind !== null && (kind !== 'out' || category !== undefined);
  // Money that came in is said in words, and so is what «متفرقه» was; any other category says enough by itself.
  const wordsNeeded = kind === 'in' || (category !== undefined && needsWords(category));
  const words = kind === 'in' ? 'in' : wordsNeeded ? 'other' : 'more';
  const to = kind === 'transfer' ? inUse.find((other) => other.id === toId) : undefined;
  const written = to ? [account, to] : [account];
  const typed = Number(amount) > 0;
  const after = kind !== null && typed ? balanceWith(account.balance, kind, amount as RialAmount) : null;
  // One with nowhere to move money to is not offered it.
  const kinds: readonly RecordKind[] = inUse.length > 0 ? ['in', 'out', 'transfer'] : ['in', 'out'];

  // Of a transfer, what is true of the account added later is not of the other: the money is still to be written there.
  const oneSide = to && oneSided(occurredOn, account, to);
  const sideOnly = (message: 'beforeOther' | 'firstDayOther') =>
    oneSide &&
    t(`moneyForm.${message}.${oneSide.kind}`, {
      name: oneSide.added,
      other: oneSide.other,
      kind: t(`moneyForm.kind.${oneSide.kind}`),
    });

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!ready) {
      return;
    }

    const wrongDay = dayProblem(occurredOn, today, written);
    const why = reasons[words].trim();
    const found = {
      amount: typed ? undefined : t('pay.amountMissing'),
      occurredOn: wrongDay
        ? (wrongDay === 'money_account.occurred_before_opening' && sideOnly('beforeOther')) || errorMessage(wrongDay)
        : undefined,
      toAccountId: kind === 'transfer' && !to ? t('moneyForm.toMissing') : undefined,
      reason: wordsNeeded && !why ? t('moneyForm.reasonMissing') : undefined,
    };
    setErrors(found);
    if (Object.values(found).some(Boolean)) {
      return;
    }

    await save(
      () =>
        kind === 'transfer'
          ? moneyApi.transfer(account.id, revision, { toAccountId: to!.id, amount: Number(amount), occurredOn })
          : moneyApi.record(account.id, revision, {
              kind,
              amount: Number(amount),
              occurredOn,
              reason: why || null,
              expenseCategoryId: category?.id ?? null,
            }),
      t('moneyForm.done', {
        title: to ? t('moneyRows.transferTo', { name: to.name }) : (category?.name ?? t('moneyRows.in')),
      }),
    );
  }

  return (
    <MoneyForm
      {...props}
      titleId={titleId}
      title={t('moneyForm.title')}
      saveLabel={ready ? t(`moneyForm.save.${kind}`) : undefined}
      onSubmit={submit}
      error={errors.form}
    >
      <Field label={t('moneyForm.kind')}>
        <div ref={chips} className="flex flex-wrap gap-2">
          {kinds.map((each) => (
            <Chip
              key={each}
              label={t(`moneyForm.kind.${each}`)}
              on={kind === each}
              onToggle={() => {
                setKind(each);
                setErrors({});
              }}
              disabled={busy}
            />
          ))}
        </div>
      </Field>

      {kind === 'out' && (
        <>
          {/* Typed here as well, it would be out of the account twice (ADR 0093 point 26). Nobody is paid in cash. */}
          {account.kind === 'bank' && <p className="text-sm text-body">{t('moneyForm.notPayments')}</p>}
          <CategoryChips
            categories={inOrder(categories).filter((each) => each.isActive || each === category)}
            chosen={category}
            typed={amount !== '' || Object.values(reasons).some(Boolean)}
            onPick={({ id }) => {
              setCategoryId(id);
              clear('expenseCategoryId');
              // That it has to be said in words may have been of the other one.
              clear('reason');
            }}
            error={errors.expenseCategoryId}
            disabled={busy}
          />
          {category?.kind === 'personal' && <p className="text-sm text-body">{t('moneyForm.personal')}</p>}
        </>
      )}

      {ready && (
        <>
          {/* From one switched off too, whose last money goes somewhere; not from one added after that day, which no
              transfer can be written in. */}
          {kind === 'in' && others.some((other) => other.openedOn <= occurredOn) && (
            <p className="text-sm text-body">{t('moneyForm.fromOwn', { transfer: t('moneyForm.kind.transfer') })}</p>
          )}
          {kind === 'transfer' && (
            <Field label={t('moneyForm.to')}>
              <div className="flex flex-wrap gap-2">
                {inUse.map((other) => (
                  <Chip
                    key={other.id}
                    label={other.name}
                    on={other.id === toId}
                    onToggle={() => {
                      setToId(other.id);
                      clear('toAccountId');
                      // What was wrong with the day may have been the other account's.
                      clear('occurredOn');
                    }}
                    disabled={busy}
                  />
                ))}
              </div>
              {errors.toAccountId && <FieldError>{errors.toAccountId}</FieldError>}
            </Field>
          )}
          <AmountField
            label={t('pay.amount')}
            value={amount}
            onChange={(next) => {
              setAmount(next);
              clear('amount');
            }}
            error={errors.amount}
            disabled={busy}
            autoFocus
          />
          <JalaliDateField
            label={t('moneyForm.occurredOn')}
            value={occurredOn}
            onChange={(day) => {
              setOccurredOn(day);
              clear('occurredOn');
            }}
            years={{ from: toJalali(earliestDay(today, written)).year, to: toJalali(today).year }}
            error={errors.occurredOn}
            disabled={busy}
          />
          {written
            .filter((each) => each.openedOn === occurredOn)
            .map((each) => (
              <p key={each.id} className="text-sm text-body">
                {(oneSide?.added === each.name && sideOnly('firstDayOther')) ||
                  t('moneyForm.firstDay', { name: each.name })}
              </p>
            ))}
          {kind !== 'transfer' && (
            <TextField
              label={t(`moneyForm.reason.${words}`)}
              hint={t(`moneyForm.reasonHint.${words}`)}
              autoComplete="off"
              maxLength={reasonMaxLength}
              value={reasons[words]}
              onChange={(event) => {
                setReasons({ ...reasons, [words]: event.target.value });
                clear('reason');
              }}
              error={errors.reason}
              disabled={busy}
            />
          )}
          <div className="flex flex-col gap-3 rounded-xl bg-subtle p-4" aria-live="polite">
            <dl className="grid gap-3 sm:grid-cols-2">
              <div className="flex flex-col gap-1">
                <dt className="text-sm text-muted">{t('stock.now')}</dt>
                <dd>
                  <AccountBalance amount={account.balance} />
                </dd>
              </div>
              <div className="flex flex-col gap-1">
                <dt className="text-sm text-muted">{t('stock.after')}</dt>
                <dd>{after === null ? t('stock.afterUnknown') : <AccountBalance amount={after} />}</dd>
              </div>
            </dl>
            {after !== null && kind !== 'in' && isBelowZero(after) && (
              <p className="text-sm text-body">{t('moneyForm.belowZero')}</p>
            )}
          </div>
        </>
      )}
    </MoneyForm>
  );
}
