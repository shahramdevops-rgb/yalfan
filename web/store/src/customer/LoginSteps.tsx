'use client';

import { unstable_isUnrecognizedActionError as isUnrecognizedActionError } from 'next/navigation';
import {
  useActionState,
  useEffect,
  useRef,
  useState,
  useTransition,
  type FormEvent,
  type ReactNode,
  type Ref,
} from 'react';
import type { checkoutWords } from '../i18n/checkout';
import { codeIn, fill } from '../i18n/numbers';
import { mainLink, textLink } from '../shell/linkStyles';
import { logIn } from './actions';
import { clockOf, firstAnswer, type LoginAnswer, type LoginAsk } from './answer';
import { Mobile } from './Mobile';

type Words = typeof checkoutWords;

interface LoginStepsProps {
  words: Words;
  /** Where the focus goes once he is logged in and the form is gone: the page's heading, by its id. */
  then: string;
}

/**
 * A customer's login in two steps (task 12.1, ADR 0099): his number, then the code sent to it. One form, whose answer is the
 * step shown next. With no script the browser sends it and the page comes back on that step (`useActionState`); with one
 * the page stays, a line that breaks is said beside the button, and a page open since before a release is loaded again,
 * as the cart's forms do (src/cart/useChange.ts).
 */
export function LoginSteps({ words, then }: LoginStepsProps) {
  const [posted, post] = useActionState(logIn, firstAnswer);
  const [answer, setAnswer] = useState<LoginAnswer>(posted);
  /** When another code can be asked for, on this device's clock. */
  const [againAt, setAgainAt] = useState<number | null>(null);
  const [sending, start] = useTransition();
  const field = useRef<HTMLInputElement>(null);

  // After each answer the field it asks for has the focus: the code's once it is sent, the wrong one to be typed again.
  // Not as the page opens, where a phone's keyboard would rise over it.
  const answered = useRef(answer);
  useEffect(() => {
    if (answered.current !== answer) {
      answered.current = answer;
      field.current?.focus();
      field.current?.select();
    }
  }, [answer]);

  function send(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    // Pressed again before the answer: one code, not two.
    if (sending) {
      return;
    }
    const form = new FormData(event.currentTarget, (event.nativeEvent as SubmitEvent).submitter);
    if (answer.step === 'code' && form.get('do') === ('change' satisfies LoginAsk)) {
      setAnswer({ step: 'number', mobile: answer.mobile, error: null });
      return;
    }
    start(async () => {
      try {
        const next = await logIn(answer, form);
        if (next.step === 'done') {
          document.getElementById(then)?.focus({ preventScroll: true });
          return;
        }
        const now = Date.now();
        start(() => {
          setAnswer(next);
          if (next.step === 'code' && next.resendAfter !== null) {
            setAgainAt(now + next.resendAfter * 1000);
          }
        });
      } catch (error) {
        if (isUnrecognizedActionError(error)) {
          window.location.reload();
        } else {
          start(() => setAnswer({ ...answer, error: 'failed' } as LoginAnswer));
        }
      }
    });
  }

  if (answer.step === 'done') {
    return null;
  }
  const quiet = sending ? 'opacity-60 delay-150' : '';
  return (
    <form action={post} onSubmit={send} noValidate className="grid max-w-[26rem] gap-5">
      {answer.step === 'number' ? (
        <>
          <Field
            key="mobile"
            ref={field}
            name="mobile"
            type="tel"
            autoComplete="tel"
            defaultValue={answer.mobile}
            label={words.mobile}
            hint={words.mobileHint}
            error={answer.error && words.errors[answer.error]}
          />
          <Ask ask="send" sending={sending} className={`${mainLink} w-full ${quiet}`}>
            {words.send}
          </Ask>
        </>
      ) : (
        <>
          <input type="hidden" name="mobile" value={answer.mobile} />
          <Field
            key="code"
            ref={field}
            name="code"
            type="text"
            inputMode="numeric"
            autoComplete="one-time-code"
            className="tracking-[0.35em]"
            label={words.code}
            hint={
              <>
                <Mobile text={words.codeHint} mobile={answer.mobile} />
                {answer.developmentCode && (
                  <span className="block">{fill(words.development, { code: answer.developmentCode })}</span>
                )}
              </>
            }
            error={answer.error && words.errors[answer.error]}
          />
          {/* First of the buttons, so the keyboard's own key presses it. */}
          <Ask ask="check" sending={sending} className={`${mainLink} w-full ${quiet}`}>
            {words.check}
          </Ask>
          <div className="flex flex-wrap items-center justify-between gap-x-6 text-sm text-ink-soft">
            <Again key={againAt} at={againAt} words={words} />
            <Ask ask="change" className={`${textLink} min-h-11`}>
              {words.change}
            </Ask>
          </div>
        </>
      )}
    </form>
  );
}

interface AskProps {
  ask: LoginAsk;
  /** Whether an answer is on its way, when pressing it does nothing. */
  sending?: boolean;
  className: string;
  children: string;
}

/** A button of the form, which says by itself what is asked for. */
function Ask({ ask, sending = false, className, children }: AskProps) {
  return (
    <button type="submit" name="do" value={ask} aria-disabled={sending || undefined} className={className}>
      {children}
    </button>
  );
}

/** Asking for another code, and until that is possible how long is left; with no script, the button alone. */
function Again({ at, words }: { at: number | null; words: Words }) {
  const [left, setLeft] = useState(() => secondsTo(at));
  useEffect(() => {
    const ticking = setInterval(() => setLeft(secondsTo(at)), 1000);
    return () => clearInterval(ticking);
  }, [at]);
  return left > 0 ? (
    <span className="flex min-h-11 items-center tabular-nums">
      {fill(words.againIn, { time: codeIn('fa', clockOf(left)) })}
    </span>
  ) : (
    <Ask ask="again" className={`${textLink} min-h-11`}>
      {words.again}
    </Ask>
  );
}

const secondsTo = (at: number | null) => (at === null ? 0 : Math.max(0, Math.ceil((at - Date.now()) / 1000)));

interface FieldProps {
  ref: Ref<HTMLInputElement>;
  name: string;
  type: 'tel' | 'text';
  inputMode?: 'numeric';
  autoComplete: string;
  defaultValue?: string;
  className?: string;
  label: string;
  hint: ReactNode;
  error: string | null;
}

/** One field, its name over it, what it is for under it, and what is wrong with it in that place's stead. */
function Field({ ref, name, label, hint, error, className = '', ...input }: FieldProps) {
  return (
    <div className="grid gap-2">
      <label htmlFor={name} className="text-lg font-semibold">
        {label}
      </label>
      <input
        ref={ref}
        id={name}
        name={name}
        dir="ltr"
        spellCheck={false}
        aria-invalid={error ? true : undefined}
        aria-describedby={error ? `${name}-error ${name}-hint` : `${name}-hint`}
        className={`h-13 rounded-full border bg-canvas px-6 text-center text-lg text-ink transition-colors duration-300 ease-store outline-none focus:border-accent focus-visible:outline-1 focus-visible:outline-accent ${error ? 'border-ink' : 'border-hair-strong'} ${className}`}
        {...input}
      />
      {error && (
        <p id={`${name}-error`} role="alert" className="font-medium text-pretty">
          {error}
        </p>
      )}
      <p id={`${name}-hint`} className="text-sm text-pretty text-ink-soft">
        {hint}
      </p>
    </div>
  );
}
