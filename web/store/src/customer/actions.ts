'use server';

import { headers } from 'next/headers';
import { createLimit } from '../security/limit';
import { visitorOf } from '../security/visitor';
import type { LoginAnswer, LoginAsk } from './answer';
import { developmentCode, endSession, sendCode, startSession } from './api';
import { dropSession, keepSession, readSession } from './session';

// A customer's login (task 12.1, ADR 0099). Each step is a form's, as the cart's changes are (src/cart/actions.ts), so it works
// with no script too, and anyone can send one with anything in it.

/**
 * What one address may ask, beside the API's own limits, which see every visitor as this one server (ADR 0099 point 12). A mobile
 * operator puts many buyers behind one address, so not few: ten codes at once and then twenty an hour, which is still less
 * than the store sends in a day, so no one address uses up everybody's; and twenty tries of a code, then two a minute.
 */
const codes = createLimit({ now: () => Date.now(), atOnce: 10, perSecond: 20 / 3600, most: 10_000 });
const tries = createLimit({ now: () => Date.now(), atOnce: 20, perSecond: 2 / 60, most: 10_000 });

/** Whether the visitor of this address may go on; said in the log when not, without the address, so buyers turned away are seen. */
function mayGoOn(limit: typeof codes, visitor: string | null, what: string): boolean {
  if (visitor === null || limit.wait(visitor) === 0) {
    return true;
  }
  console.warn(`A visitor was told to wait: too many ${what} from one address.`);
  return false;
}

/** A field's text; what is no form at all, which a call made by hand can be, has none. */
function typed(form: unknown, name: string): string {
  const value = form instanceof FormData ? form.get(name) : null;
  return typeof value === 'string' ? value.trim().slice(0, 40) : '';
}

/** The step a form of the login leads to. What went before is not read: the form says all of it itself. */
export async function logIn(_before: LoginAnswer, form: FormData): Promise<LoginAnswer> {
  const mobile = typed(form, 'mobile');
  const ask = typed(form, 'do') as LoginAsk;
  try {
    switch (ask) {
      case 'change':
        return { step: 'number', mobile, error: null };
      case 'check':
        return await check(mobile, typed(form, 'code'));
      default:
        return await send(mobile, ask === 'again' ? 'code' : 'number');
    }
  } catch (error) {
    console.error('A customer could not go on with the login.', error);
    return { step: ask === 'check' || ask === 'again' ? 'code' : 'number', mobile, error: 'failed', resendAfter: null };
  }
}

/** `from` is the step it was asked in, where a refusal is said. */
async function send(mobile: string, from: 'number' | 'code'): Promise<LoginAnswer> {
  const visitor = visitorOf(await headers());
  if (!mayGoOn(codes, visitor, 'login codes')) {
    return { step: from, mobile, error: 'noMore', resendAfter: null };
  }
  const answer = await sendCode(mobile);
  if (typeof answer === 'string') {
    // Nothing was sent: a number mistyped is not one of his codes.
    if (visitor !== null) {
      codes.giveBack(visitor);
    }
    return { step: from, mobile, error: answer, resendAfter: null };
  }
  return {
    step: 'code',
    mobile,
    error: null,
    resendAfter: answer.resendAfter,
    ...(process.env.NODE_ENV === 'development' && { developmentCode: await developmentCode(mobile) }),
  };
}

async function check(mobile: string, code: string): Promise<LoginAnswer> {
  const may = mayGoOn(tries, visitorOf(await headers()), 'tries of a login code');
  const answer = may ? await startSession(mobile, code) : 'tooMany';
  if (typeof answer === 'string') {
    return { step: 'code', mobile, error: answer, resendAfter: null };
  }
  await keepSession(answer);
  return { step: 'done' };
}

/** Logs the visitor out of this browser, whether or not the API answers: his cookie is ours to take away. */
export async function logOut(): Promise<void> {
  const secret = await readSession();
  await dropSession();
  if (secret !== null) {
    await endSession(secret).catch((error: unknown) => {
      console.error('A session could not be ended on the server; its cookie is gone.', error);
    });
  }
}
