import type { IncomingMessage } from 'node:http';
import { json } from 'node:stream/consumers';
import type { components } from '../src/shared/api/schema';
import { ownOrder, placeOrder } from './orders.ts';

// The customer's door of the stand-in API (ADR 0099): a login as the real one answers it, with no SMS, and his
// orders (screens/orders.ts). What each number and code does is written here, for the tests (screens/checkout.spec.ts).

export const numbers = {
  /** Has its code, and may ask for another two minutes later. */
  usual: '09121234567',
  /** May ask for another a second later. */
  quick: '09121234568',
  /** Has had as many as a number gets. */
  exhausted: '09121234569',
};

export const codes = { right: '123456', wrong: '000000', late: '999999' };

/** The sessions open now, by their secret, each with its number. */
const sessions = new Map<string, string>();

interface Answer {
  status: number;
  body?: object;
}

const refusal = (status: number, code: string, field?: string): Answer => ({
  status,
  body: { status, code, ...(field && { errors: [{ field, code: 'validation.invalid_format' }] }) },
});

const latin = (text: string | null | undefined) =>
  (text ?? '').replace(/[۰-۹]/g, (digit) => String('۰۱۲۳۴۵۶۷۸۹'.indexOf(digit)));

/** The answer to a request of that door. */
export async function customerAnswer(request: IncomingMessage, path: string): Promise<Answer> {
  const secret = /^Customer (.+)$/.exec(request.headers.authorization ?? '')?.[1] ?? '';
  const mobileNumber = sessions.get(secret);
  const order = /^\/customer\/orders\/(\d+)$/.exec(path)?.[1];
  if (request.method === 'GET' && order) {
    return mobileNumber ? ownOrder(mobileNumber, Number(order)) : refusal(401, 'auth.unauthenticated');
  }
  switch (`${request.method} ${path}`) {
    case 'GET /customer/me':
      return mobileNumber ? { status: 200, body: { mobileNumber } } : refusal(401, 'auth.unauthenticated');
    case 'POST /customer/orders':
      return mobileNumber
        ? placeOrder(mobileNumber, (await json(request)) as components['schemas']['PlaceOrderCommand'])
        : refusal(401, 'auth.unauthenticated');
    case 'POST /customer/auth/logout':
      return sessions.delete(secret) ? { status: 204 } : refusal(401, 'auth.unauthenticated');
    case 'POST /customer/auth/otp': {
      const mobile = latin(((await json(request)) as { mobileNumber?: string }).mobileNumber);
      if (!/^09\d{9}$/.test(mobile)) {
        return refusal(400, 'validation.failed', 'mobileNumber');
      }
      return mobile === numbers.exhausted
        ? refusal(422, 'identity.codes_exhausted')
        : { status: 200, body: { expiresInSeconds: 120, resendAfterSeconds: mobile === numbers.quick ? 1 : 120 } };
    }
    case 'POST /customer/auth/login': {
      const asked = (await json(request)) as { mobileNumber?: string; code?: string };
      const code = latin(asked.code);
      if (!/^\d{6}$/.test(code)) {
        return refusal(400, 'validation.failed', 'code');
      }
      if (code !== codes.right) {
        return refusal(401, code === codes.late ? 'identity.otp_expired' : 'identity.otp_invalid');
      }
      const mobile = latin(asked.mobileNumber);
      // As long as a real one, 43 characters, and each another.
      const token = `${String(sessions.size + 1).padStart(6, '0')}${Math.random().toString(36).slice(2).padEnd(37, 'x')}`;
      sessions.set(token.slice(0, 43), mobile);
      const expiresAt = new Date(Date.now() + 30 * 24 * 60 * 60 * 1000).toISOString();
      return { status: 200, body: { token: token.slice(0, 43), expiresAt } };
    }
    default:
      return refusal(404, 'screens.unanswered');
  }
}
