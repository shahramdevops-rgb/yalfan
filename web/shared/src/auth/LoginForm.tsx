import { useEffect, useState, type FormEvent, type ReactNode } from 'react';
import { fieldCode, type Problem } from '../api/problem';
import { digitsOnly, formatCountdown, toPersianDigits } from '../format/digits';
import { t } from '../i18n/fa';
import { BagMark } from '../ui/BagMark';
import { Button } from '../ui/Button';
import { TextField } from '../ui/TextField';

/** What a call to the door's login routes gave: its value, or the problem the API answered. */
export type ApiResult<T> = { ok: true; value: T } | { ok: false; problem: Problem };

/** The door's own login calls (ADR 0046): the panel's go to /panel/auth, the app's to /app/auth. */
export interface LoginCalls {
  /** Asks for a code. The answer is the same for every number (ADR 0012). */
  requestCode: (mobileNumber: string) => Promise<ApiResult<{ resendAfterSeconds: number }>>;
  /** Logs in with the code; on success the app's session store holds the new session. */
  login: (mobileNumber: string, code: string) => Promise<ApiResult<void>>;
  /**
   * Development only, until the SMS provider is connected: the code the API kept instead of
   * sending it, shown at the top of the page (ADR 0012). Left out of a production build.
   */
  developmentCode?: (mobileNumber: string) => Promise<string | undefined>;
}

interface LoginFormProps {
  calls: LoginCalls;
  /** The workshop's name over the card, and the line under it that says which app this is. */
  name: string;
  subtitle: string;
  /** The card's heading. */
  title: string;
  /** The sentence after a code was asked for, which never says whether the number is known. */
  codeSentTo: (mobile: string) => string;
  /** The app's words for an error code (each app maps the API's codes itself). */
  errorMessage: (code: string | undefined) => string;
  onSignedIn: () => void;
  /** Under the form, the app's offer to install it (ADR 0053); the panel puts nothing there. */
  after?: ReactNode;
}

type Step = { name: 'mobile' } | { name: 'code'; mobile: string; resendAt: number };

/**
 * The login of both doors, the panel's and the app's (ADR 0046, ADR 0049): two steps, one field
 * each, the mobile number, then the code from the SMS (ADR 0012). There is no password to forget.
 * One form for both, so the two doors behave alike and a fix reaches both.
 */
export function LoginForm({
  calls,
  name,
  subtitle,
  title,
  codeSentTo,
  errorMessage,
  onSignedIn,
  after,
}: LoginFormProps) {
  const [step, setStep] = useState<Step>({ name: 'mobile' });
  const [mobile, setMobile] = useState('');
  const [code, setCode] = useState('');
  const [error, setError] = useState<string>();
  const [busy, setBusy] = useState(false);
  // Development only, until the SMS provider is connected: the code, shown at the top.
  const [shownCode, setShownCode] = useState<string>();

  /** The message for a refused request, preferring the error of the step's own field. */
  const messageFor = (problem: Problem, field: string) => errorMessage(fieldCode(problem, field) ?? problem.code);

  async function sendCode(number: string) {
    setBusy(true);
    setError(undefined);
    const result = await calls.requestCode(number);
    setBusy(false);

    if (!result.ok) {
      setError(messageFor(result.problem, 'mobileNumber'));
      return;
    }

    setCode('');
    setStep({ name: 'code', mobile: number, resendAt: Date.now() + result.value.resendAfterSeconds * 1000 });
    if (calls.developmentCode) {
      setShownCode(await calls.developmentCode(number));
    }
  }

  async function submitCode(event: FormEvent, number: string) {
    event.preventDefault();
    const digits = digitsOnly(code);
    if (digits.length !== 6) {
      setError(t('login.codeFormat'));
      return;
    }

    setBusy(true);
    setError(undefined);
    const result = await calls.login(number, digits);
    setBusy(false);

    if (result.ok) {
      onSignedIn();
    } else {
      setError(messageFor(result.problem, 'code'));
    }
  }

  return (
    <main className="flex min-h-dvh items-center justify-center px-4 py-10">
      {step.name === 'code' && shownCode && (
        <div
          role="status"
          className="fixed inset-x-0 top-0 z-10 bg-warning-fill px-4 py-3 text-center text-warning-strong"
        >
          <p className="text-lg font-bold">
            {t('login.devCode')} <span dir="ltr">{toPersianDigits(shownCode)}</span>
          </p>
          <p className="text-xs">{t('login.devCodeNote')}</p>
        </div>
      )}
      <div className="w-full max-w-sm">
        <div className="mb-8 flex flex-col items-center gap-3 text-center">
          <BagMark className="size-14" />
          <div>
            <p className="text-2xl font-bold text-ink">{name}</p>
            <p className="text-sm text-body">{subtitle}</p>
          </div>
        </div>

        <div className="rounded-2xl bg-surface p-6 shadow-sm ring-1 ring-line">
          <h1 className="mb-5 text-lg font-bold">{title}</h1>

          {step.name === 'mobile' ? (
            <form
              onSubmit={(event) => {
                event.preventDefault();
                void sendCode(digitsOnly(mobile));
              }}
              className="flex flex-col gap-5"
              noValidate
            >
              <TextField
                label={t('login.mobileLabel')}
                hint={t('login.mobileHint')}
                error={error}
                value={mobile}
                onChange={(event) => setMobile(event.target.value)}
                inputMode="tel"
                autoComplete="tel"
                maxLength={20}
                autoFocus
                required
              />
              <Button type="submit" busy={busy} disabled={digitsOnly(mobile).length === 0}>
                {t('login.sendCode')}
              </Button>
            </form>
          ) : (
            <form onSubmit={(event) => void submitCode(event, step.mobile)} className="flex flex-col gap-5" noValidate>
              <p className="text-sm leading-6 text-body">{codeSentTo(toPersianDigits(step.mobile))}</p>
              <TextField
                label={t('login.codeLabel')}
                error={error}
                value={code}
                onChange={(event) => setCode(event.target.value)}
                inputMode="numeric"
                autoComplete="one-time-code"
                maxLength={12}
                autoFocus
                required
              />
              <Button type="submit" busy={busy} disabled={digitsOnly(code).length === 0}>
                {t('login.submit')}
              </Button>
              <div className="flex items-center justify-between">
                <ResendButton resendAt={step.resendAt} disabled={busy} onResend={() => void sendCode(step.mobile)} />
                <Button
                  variant="link"
                  onClick={() => {
                    setError(undefined);
                    setShownCode(undefined);
                    setStep({ name: 'mobile' });
                  }}
                >
                  {t('login.changeMobile')}
                </Button>
              </div>
            </form>
          )}
        </div>
        {/* Hidden while what is given draws nothing, so the form stays where it was. */}
        {after && <div className="mt-6 empty:hidden">{after}</div>}
      </div>
    </main>
  );
}

/** Counts down the wait the API asks for between two codes (2 minutes, ADR 0012). */
function ResendButton({ resendAt, disabled, onResend }: { resendAt: number; disabled: boolean; onResend: () => void }) {
  const [now, setNow] = useState(() => Date.now());

  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), 1000);
    return () => clearInterval(timer);
  }, [resendAt]);

  const secondsLeft = (resendAt - now) / 1000;
  if (secondsLeft > 0) {
    return <span className="text-sm text-muted">{t('login.resendIn', { time: formatCountdown(secondsLeft) })}</span>;
  }

  return (
    <Button variant="link" disabled={disabled} onClick={onResend}>
      {t('login.resend')}
    </Button>
  );
}
