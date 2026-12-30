import createClient from 'openapi-fetch';
import { apiUrl } from '../catalog/api';
import type { paths } from '../shared/api/schema';

// The customer's door of the API (task 12.1, ADR 0099), called by the store's own server alone: the browser never sees the
// API, nor the API the browser's cookie. Nothing of it is kept, unlike the catalog: each answer is one person's.

/** Why the API refused, by its stable codes. */
export type Refusal = 'mobile' | 'code' | 'wrong' | 'expired' | 'noMore';

/** That door, for his orders as well (src/order/api.ts). */
export const customerApi = () => createClient<paths>({ baseUrl: apiUrl(), cache: 'no-store' });
export const soon = () => AbortSignal.timeout(5_000);
export const asCustomer = (token: string) => ({ Authorization: `Customer ${token}` });

/** What a refusal says, in words of the page; anything else is a fault of ours and is thrown. */
export function refusalIn(status: number, body: unknown): Refusal {
  const { code, errors } = (body ?? {}) as { code?: string; errors?: { field?: string }[] };
  switch (code) {
    case 'identity.otp_invalid':
      return 'wrong';
    case 'identity.otp_expired':
      return 'expired';
    case 'identity.codes_exhausted':
      return 'noMore';
  }
  const field = status === 400 ? errors?.[0]?.field : undefined;
  if (field === 'mobileNumber') {
    return 'mobile';
  }
  if (field === 'code') {
    return 'code';
  }
  throw new Error(`The API's customer door answered ${status} (${code ?? 'no code'}).`);
}

/** Has a code sent to a number; how many seconds until another can be. */
export async function sendCode(mobileNumber: string): Promise<{ resendAfter: number } | Refusal> {
  const { data, error, response } = await customerApi().POST('/customer/auth/otp', {
    body: { mobileNumber },
    signal: soon(),
  });
  return data ? { resendAfter: data.resendAfterSeconds } : refusalIn(response.status, error);
}

/** Trades the code for a session. */
export async function startSession(
  mobileNumber: string,
  code: string,
): Promise<{ token: string; expiresAt: string } | Refusal> {
  const { data, error, response } = await customerApi().POST('/customer/auth/login', {
    body: { mobileNumber, code },
    signal: soon(),
  });
  return data ?? refusalIn(response.status, error);
}

/** Whose session it is, or nothing once it is over. */
export async function customerOf(token: string): Promise<{ mobileNumber: string } | null> {
  const { data, response } = await customerApi().GET('/customer/me', { headers: asCustomer(token), signal: soon() });
  if (data) {
    return data;
  }
  if (response.status === 401) {
    return null;
  }
  throw new Error(`The API's customer door answered ${response.status} for a session.`);
}

/** Ends a session on the server too, so the cookie's copy, if someone has one, opens nothing. */
export async function endSession(token: string): Promise<void> {
  const { response } = await customerApi().POST('/customer/auth/logout', {
    headers: asCustomer(token),
    signal: soon(),
  });
  // One that is over already is what was asked for.
  if (!response.ok && response.status !== 401) {
    throw new Error(`The API's customer door answered ${response.status} for a logout.`);
  }
}

/** The code just sent, on the developer's machine, where no SMS is: the API has this address in Development alone. */
export async function developmentCode(mobileNumber: string): Promise<string | undefined> {
  const answer = await fetch(`${apiUrl()}/customer/auth/dev/otp`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ mobileNumber }),
    cache: 'no-store',
    signal: soon(),
  });
  return answer.ok ? ((await answer.json()) as { code: string }).code : undefined;
}
