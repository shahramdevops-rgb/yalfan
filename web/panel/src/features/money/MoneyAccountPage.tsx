import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useId, useRef, useState, type RefObject } from 'react';
import { useParams } from 'react-router';
import { toProblem } from '@yalfan/shared/api/problem';
import { formatDay } from '@yalfan/shared/format/dates';
import { Button } from '@yalfan/shared/ui/Button';
import { Card, CardHeader } from '@yalfan/shared/ui/Card';
import { FieldError } from '@yalfan/shared/ui/FieldError';
import { Money } from '@yalfan/shared/ui/Money';
import { Notice } from '@yalfan/shared/ui/Notice';
import { NotFoundPage } from '../../app/NotFoundPage';
import { isReading, useOnlyKept } from '../../shared/api/reading';
import { attempt } from '../../shared/api/refusal';
import { createSerialWrite, type Write } from '../../shared/api/serialWrites';
import { t } from '../../shared/i18n/fa';
import { Field } from '../../shared/ui/Form';
import { InlineName } from '../../shared/ui/InlineName';
import { useListAddress } from '../../shared/ui/listAddress';
import { PageHeader } from '../../shared/ui/PageHeader';
import { ListSkeleton, LoadError } from '../../shared/ui/QueryStates';
import { Switch } from '../../shared/ui/Switch';
import { useOneForm } from '../../shared/ui/useOneForm';
import { useOthersChanges } from '../../shared/ui/useOthersChanges';
import { useSession } from '../auth/useSession';
import { AccountBalance } from './AccountBalance';
import { KindChips } from './KindChips';
import { isBelowZero, lastNumber, mayBeTakenBack, maySeeMoney, moneyAddress, nameMaxLength } from './money';
import {
  moneyAccountKey,
  moneyApi,
  moneyListKey,
  olderMovementsKey,
  type MoneyAccount,
  type MoneyAccountFields,
  type MoneyAccountPageData,
} from './moneyApi';
import { MoneyRowsCard } from './MoneyRowsCard';
import { OpeningForm } from './OpeningForm';
import { RecordForm } from './RecordForm';
import { TakeBackMoney } from './TakeBackMoney';
import type { MoneyFormProps } from './useMoneySave';

const back = { to: moneyAddress, label: t('moneyAccounts.back') };

/** The forms of the page, one open at a time; a row taken back is named by its id. */
type MoneyFormName = 'record' | 'opening' | `takeBack:${string}`;

/**
 * One of the workshop's own accounts (task 7.1b, ADR 0093): what is in it, money that came in, went out or went to
 * another of them, and every row that adds up to it. Its kind and what was in it on its first day stand last, since they
 * are set once. Only the owner and the manager see it; the API refuses everyone else as well.
 */
export function MoneyAccountPage() {
  const session = useSession();
  const { id = '' } = useParams();
  if (!maySeeMoney(session.status === 'signedIn' ? session.user.role : undefined)) {
    return <NotFoundPage />;
  }

  // Keyed by the account, so nothing typed in one carries over to another.
  return <Account key={id} id={id} />;
}

function Account({ id }: { id: string }) {
  const page = useQuery({ queryKey: moneyAccountKey(id), queryFn: () => moneyApi.read(id) });
  const onlyKept = useOnlyKept(page);

  // Read afresh when the page opens: money is recorded from what it shows.
  if (isReading(page)) {
    return <ListSkeleton rows={6} />;
  }

  if (!page.data || onlyKept) {
    return (
      <div className="flex max-w-3xl flex-col gap-4">
        <PageHeader back={back} />
        {toProblem(page.error).code === 'money_account.not_found' ? (
          <p className="text-body">{t('moneyAccounts.missing')}</p>
        ) : (
          <LoadError error={page.error} onRetry={() => void page.refetch()} />
        )}
      </div>
    );
  }

  return <AccountView data={page.data} reload={() => page.refetch({ throwOnError: true })} />;
}

interface AccountViewProps {
  data: MoneyAccountPageData;
  /** Reads the account and its rows again; rejects when it could not. */
  reload: () => Promise<unknown>;
}

function AccountView({ data, reload }: AccountViewProps) {
  const { latest, others, categories } = data;
  const queryClient = useQueryClient();
  const key = moneyAccountKey(data.account.id);
  // What a row is typed from is the last row the page shows, never the number of an account read apart from its rows
  // (ADR 0093 point 14).
  const revision = lastNumber(latest);
  const changes = useOthersChanges(revision);
  const form = useOneForm<MoneyFormName>(revision);
  const address = useListAddress();
  // What the last save answered, when its rows could not be read again: what is in the account is right all the same.
  // Until they are read nothing more is recorded, or it would be typed beside rows that lack the last one.
  const [answered, setAnswered] = useState<MoneyAccount>();
  const unread = answered && answered.revision > data.account.revision ? answered : undefined;
  const account = unread
    ? { ...data.account, balance: unread.balance, openingBalance: unread.openingBalance }
    : data.account;
  const held = form.busy || unread !== undefined;
  const write = useAccountWrites(account.id);

  // The first page is the one read with the account, by the page itself, so nothing is asked here; the older ones are read
  // as they are asked for.
  const first = useQuery({
    queryKey: key,
    queryFn: () => moneyApi.read(account.id),
    select: (read) => read.latest,
    enabled: false,
  });
  const older = useQuery({
    queryKey: olderMovementsKey(account.id, revision, address.page),
    queryFn: () => moneyApi.movements(account.id, address.page),
    enabled: address.page > 1,
    placeholderData: keepPreviousData,
  });
  const rows = address.page > 1 ? older : first;

  const recordButton = useRef<HTMLButtonElement>(null);
  const openingButton = useRef<HTMLButtonElement>(null);
  const rowsHeading = useRef<HTMLHeadingElement>(null);

  // After a wrong opening balance is taken back the right one is written, so the focus goes to where that is done, once
  // it can be pressed: its button is drawn only with the account as it is now, which may come after the dialog closes.
  const toOpening = useRef(false);
  useEffect(() => {
    if (toOpening.current && !held && openingButton.current) {
      toOpening.current = false;
      openingButton.current.focus();
    }
  }, [held, account.openingBalance]);

  // Back to the last rows after a save, unless the person has left meanwhile: the router would then clear the address of
  // the page they are on now.
  const here = useRef(true);
  useEffect(() => {
    here.current = true;
    return () => {
      here.current = false;
    };
  }, []);
  const toLastRows = () => {
    if (here.current && address.page > 1) {
      address.replacePage(1);
    }
  };

  const takingBack = rows.data?.items.find((row) => form.open === `takeBack:${row.id}` && mayBeTakenBack(row));
  const shared = {
    account,
    revision,
    busy: form.busy,
    setBusy: form.setBusy,
    onSaved: async (next: MoneyAccount) => {
      changes.saved(next.revision);
      void queryClient.invalidateQueries({ queryKey: moneyListKey });
      try {
        await reload();
      } catch {
        setAnswered(next);
      }

      toLastRows();
      form.close();
    },
    onStale: async () => {
      await reload();
      // To the row that landed, when there is one. With none the person stays where they were, or an older row's dialog
      // would go with its page and never say why it was refused.
      const read = queryClient.getQueryData<MoneyAccountPageData>(key);
      if (read && lastNumber(read.latest) !== revision) {
        toLastRows();
      }
    },
    onClose: form.close,
  } satisfies Omit<MoneyFormProps, 'line'>;

  return (
    <div className="flex max-w-3xl flex-col gap-6">
      <PageHeader back={back} />

      <Card>
        <AccountHead account={account} write={write} />
        {changes.changed && (
          <div role="alert">
            <Notice tone="warning">{t('moneyAccount.changed')}</Notice>
          </div>
        )}
        <dl className="flex flex-col gap-1 rounded-xl bg-brand-soft p-4">
          <dt className="text-sm text-body">{t('stock.onHand')}</dt>
          <dd>
            <AccountBalance amount={account.balance} hero />
          </dd>
        </dl>
        {isBelowZero(account.balance) && <Notice tone="warning">{t('moneyAccount.belowZeroNote')}</Notice>}
        {unread && (
          <div role="alert">
            <Notice tone="warning">{t('moneyAccount.unread')}</Notice>
          </div>
        )}
        {form.open === 'record' ? (
          <RecordForm {...shared} others={others} categories={categories} line={recordButton} />
        ) : (
          <div className="flex">
            <Button
              ref={recordButton}
              disabled={form.busy}
              onClick={() => {
                if (unread) {
                  // Failed once more, the page says so as before.
                  reload().catch(() => undefined);
                  return;
                }

                // A row is typed beside the last ones, or one already there would be typed again.
                toLastRows();
                form.show('record');
              }}
            >
              {t(unread ? 'moneyAccount.readRows' : 'moneyForm.open')}
            </Button>
          </div>
        )}
      </Card>

      <MoneyRowsCard
        rows={rows}
        page={address.page}
        onGo={(page) => {
          address.goToPage(page);
          rowsHeading.current?.scrollIntoView();
        }}
        onReplacePage={address.replacePage}
        disabled={held}
        onTakeBack={(row) => form.show(`takeBack:${row.id}`)}
        heading={rowsHeading}
      />
      {takingBack && (
        <TakeBackMoney
          key={takingBack.id}
          {...shared}
          onSaved={async (next) => {
            toOpening.current = takingBack.kind === 'opening';
            await shared.onSaved(next);
          }}
          movement={takingBack}
          returnFocus={rowsHeading}
        />
      )}

      <SettingsCard
        {...shared}
        busy={held}
        write={write}
        opening={form.open === 'opening'}
        onOpen={() => form.show('opening')}
        line={openingButton}
      />
    </div>
  );
}

/**
 * The account's name, kind and switch, changed one after another, each from the last answer (ADR 0025). Only these three
 * are kept from it: what is in the account comes with its rows.
 */
function useAccountWrites(id: string): Write<MoneyAccount> {
  const queryClient = useQueryClient();
  const queue = useRef<Promise<unknown>>(Promise.resolve());
  const key = moneyAccountKey(id);

  return (send) =>
    createSerialWrite<MoneyAccount>(
      queue,
      // The page draws only once the account is loaded, so a change never comes before it.
      () => queryClient.getQueryData<MoneyAccountPageData>(key)!.account,
      ({ name, kind, isActive }) => {
        const unread = queryClient.getQueryState(key)?.status === 'error';
        queryClient.setQueryData<MoneyAccountPageData>(
          key,
          (before) => before && { ...before, account: { ...before.account, name, kind, isActive } },
        );
        void queryClient.invalidateQueries({ queryKey: moneyListKey });
        // Kept like this, rows that could not be read again would pass for ones that were, so they are asked for once more.
        if (unread) {
          void queryClient.invalidateQueries({ queryKey: key });
        }
      },
    )(send);
}

interface PartProps {
  account: MoneyAccount;
  write: Write<MoneyAccount>;
}

/** Its name, edited where it stands, and its switch. */
function AccountHead({ account, write }: PartProps) {
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string>();

  async function setActive(isActive: boolean) {
    setBusy(true);
    setError(
      await attempt(
        () => write((current) => moneyApi.setActive(current.id, isActive)),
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
            value={account.name}
            muted={!account.isActive}
            maxLength={nameMaxLength}
            onSave={(name) =>
              attempt(
                () => write((current) => moneyApi.update(current.id, { ...current, name })),
                () => undefined,
                'name',
              )
            }
          />
        </div>
        <div className="flex shrink-0 flex-col items-center gap-1 pt-1">
          <span className="text-xs text-muted">{t('list.columnActive')}</span>
          <Switch
            checked={account.isActive}
            onChange={(isActive) => void setActive(isActive)}
            label={t('list.activeLabel', { name: account.name })}
            disabled={busy}
          />
        </div>
      </div>
      {!account.isActive && <Notice tone="warning">{t('moneyAccount.inactiveNote')}</Notice>}
      {error && <FieldError>{error}</FieldError>}
    </>
  );
}

interface SettingsCardProps extends PartProps, Omit<MoneyFormProps, 'line'> {
  /** Whether the opening balance is being written. */
  opening: boolean;
  onOpen: () => void;
  line: RefObject<HTMLButtonElement | null>;
}

/** A bank or the cash, and what was in it on its first day: set once, and seldom put right. */
function SettingsCard({ write, opening, onOpen, line, ...form }: SettingsCardProps) {
  const { account } = form;
  const titleId = useId();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string>();

  async function setKind(kind: MoneyAccountFields['kind']) {
    setBusy(true);
    setError(
      await attempt(
        () => write((current) => moneyApi.update(current.id, { ...current, kind })),
        () => undefined,
        'kind',
      ),
    );
    setBusy(false);
  }

  return (
    <Card labelledBy={titleId}>
      <CardHeader id={titleId} title={t('moneyAccount.settings')} />
      <Field label={t('moneyKind.label')}>
        <KindChips
          kind={account.kind}
          onPick={(kind) => {
            if (kind !== account.kind) {
              void setKind(kind);
            }
          }}
          disabled={busy}
        />
        {error && <FieldError>{error}</FieldError>}
      </Field>

      {opening ? (
        <OpeningForm {...form} line={line} />
      ) : (
        <Field
          label={t('moneyAccount.openingOn', { date: formatDay(account.openedOn) })}
          hint={account.openingBalance > 0 ? t('moneyAccount.openingFix') : undefined}
        >
          <Money amount={account.openingBalance} />
          {account.openingBalance === 0 && (
            <div className="flex pt-1">
              <Button ref={line} variant="secondary" disabled={form.busy} onClick={onOpen}>
                {t('moneyAccount.openingWrite')}
              </Button>
            </div>
          )}
        </Field>
      )}
    </Card>
  );
}
