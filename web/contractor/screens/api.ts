import type { Page } from '@playwright/test';
import * as sample from './sample';

interface Answer {
  status?: number;
  body?: unknown;
}

/** What the sample API answers, per screen: his session, his work and his account; each work order from `sample.details`. */
export interface SampleApi {
  signedIn: boolean;
  work?: unknown;
  account?: unknown;
}

/**
 * Answers the app's requests to the API (/app/*) as the real one would, from the sample data, and
 * collects every request it has no answer for, so a test can fail on it by name. Only /app/: a
 * request to the panel's routes would be an answer of the wrong door, and goes unanswered.
 */
export async function answerApi(page: Page, api: SampleApi): Promise<string[]> {
  const unanswered: string[] = [];
  const table: [method: string, path: RegExp, answer: (match: RegExpExecArray) => Answer][] = [
    [
      'POST',
      /^\/app\/auth\/refresh$/,
      () => (api.signedIn ? { body: sample.session } : { status: 401, body: { code: 'identity.refresh_invalid' } }),
    ],
    ['POST', /^\/app\/auth\/otp$/, () => ({ body: { expiresInSeconds: 120, resendAfterSeconds: 120 } })],
    ['POST', /^\/app\/auth\/logout$/, () => ({ status: 204 })],
    ['GET', /^\/app\/work-orders$/, () => ({ body: api.work ?? sample.work })],
    [
      'GET',
      /^\/app\/work-orders\/([^/]+)$/,
      ([, id = '']) => {
        const details = sample.details[id];
        return details ? { body: details } : { status: 404, body: { code: 'production.work_order_not_found' } };
      },
    ],
    ['GET', /^\/app\/account$/, () => ({ body: api.account ?? sample.owed })],
  ];

  // Playwright asks the last route added first, so a test adds an answer of its own after this one.
  const isApi = (url: URL) => url.pathname.startsWith('/app/') || url.pathname.startsWith('/panel/');
  await page.route(isApi, async (route) => {
    const request = route.request();
    const url = new URL(request.url());
    for (const [method, path, answer] of table) {
      const match = path.exec(url.pathname);
      if (method === request.method() && match) {
        const { status = 200, body } = answer(match);
        await route.fulfill(body === undefined ? { status } : { status, json: body });
        return;
      }
    }

    unanswered.push(`${request.method()} ${url.pathname}${url.search}`);
    await route.fulfill({ status: 500, json: { code: 'screens.unanswered' } });
  });

  return unanswered;
}
