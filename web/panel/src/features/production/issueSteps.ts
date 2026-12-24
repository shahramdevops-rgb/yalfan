// What issuing work works out (task 2.9), kept apart from the components so it is tested without a
// browser: which step the address and what is typed allow, the address of each step, what the
// typed terms say, and which step an API refusal belongs to.
import { t } from '../../shared/i18n/fa';
import { dueFromDays, modelTitle } from './orderForm';
import type { RateKind } from './workOrdersApi';

/** The five steps as drawn in 2.0 and chosen by the owner (docs/design/flows.md). */
export const steps = ['who', 'job', 'count', 'rate', 'check'] as const;
export type Step = (typeof steps)[number];

/**
 * How the steps were opened: from «صدور کار», which starts with the contractor, or from an order's page,
 * beside the part to give out (2.12b, ADR 0003 point 28), where the job is known and is not asked.
 */
export type Way = 'contractor' | 'order';

const orderSteps: readonly Step[] = steps.filter((step) => step !== 'job');

export const stepsOf = (way: Way): readonly Step[] => (way === 'order' ? orderSteps : steps);

/**
 * The choices so far, in the address (decided on the plan of 2.9), so the browser's back button
 * goes back one step and a reload keeps them. What is typed (the count, the days, the rate) is not
 * kept there: it is retyped after a reload.
 */
export interface IssueAddress {
  contractor: string | null;
  order: string | null;
  part: string | null;
  /** The step asked for past the job: `rate` or `check`; anything else is the count. */
  step: string | null;
  /** The work order just issued, shown on the page that says so. */
  issued: string | null;
}

/** The choices in the address; from an order's page the order is in the path, given here as `order`. */
export function readAddress(params: URLSearchParams, order?: string): IssueAddress {
  const read = (name: string) => params.get(name) || null;
  return {
    contractor: read('contractor'),
    order: order ?? read('order'),
    part: read('part'),
    step: read('step'),
    issued: read('issued'),
  };
}

/** The choices a step's address carries. */
export interface Choices {
  contractor?: string | null;
  order?: string | null;
  part?: string | null;
}

/** The page's address for a step, carrying only the choices made before it. */
export function addressOf(step: Step, choices: Choices): string {
  const params = new URLSearchParams();
  if (step !== 'who' && choices.contractor) {
    params.set('contractor', choices.contractor);
  }

  if ((step === 'count' || step === 'rate' || step === 'check') && choices.order && choices.part) {
    params.set('order', choices.order);
    params.set('part', choices.part);
  }

  if (step === 'rate' || step === 'check') {
    params.set('step', step);
  }

  const search = params.toString();
  return search ? `/work-orders/new?${search}` : '/work-orders/new';
}

/** The page that says a work order was issued, with the contractor kept for the next one. */
export const issuedAddress = (contractor: string, workOrder: string) =>
  `/work-orders/new?${new URLSearchParams({ contractor, issued: workOrder }).toString()}`;

/** An order's page, which the steps opened from it go back to. */
export const orderAddress = (order: string) => `/orders/${order}`;

/**
 * The address of a step opened from an order's page: under the order's own, so the way back and the
 * menu stay with the orders. The part is in it from the first step, and the contractor once picked.
 */
export function giveAddress(step: Step, choices: { order: string; part: string; contractor?: string | null }): string {
  const params = new URLSearchParams({ part: choices.part });
  if (step !== 'who' && choices.contractor) {
    params.set('contractor', choices.contractor);
  }

  if (step === 'rate' || step === 'check') {
    params.set('step', step);
  }

  return `${orderAddress(choices.order)}/give?${params.toString()}`;
}

/** The page that says a work order was issued, when its steps were opened from the order's page. */
export const givenAddress = (order: string, contractor: string, workOrder: string) =>
  `${orderAddress(order)}/give?${new URLSearchParams({ contractor, issued: workOrder }).toString()}`;

/** The terms typed in steps 3 and 4: Latin digits, '' when empty; no rate chosen at the start. */
export interface Terms {
  count: string;
  days: string;
  rateKind: RateKind | null;
  otherRate: string;
}

export const noTerms: Terms = { count: '', days: '', rateKind: null, otherRate: '' };

/** What is wrong with the count typed, against the pieces left of the part. */
export function countProblem(count: string, left: number): 'missing' | 'over' | null {
  const pieces = Number(count);
  if (count === '' || pieces < 1) {
    return 'missing';
  }

  return pieces > left ? 'over' : null;
}

/** The day the work is due back, from the days typed (1 to 365, required for a work order), or null. */
export function dueOnOf(days: string, today: string): string | null {
  const due = dueFromDays(days, today);
  return due.kind === 'day' ? due.day : null;
}

/** The answer to the rate question, asked whenever a contractor is chosen: issuing, and moving (2.9c). */
export type RateAnswer = Pick<Terms, 'rateKind' | 'otherRate'>;

export const noRate: RateAnswer = { rateKind: null, otherRate: '' };

/** The rate the work order will copy, in Rial, or null while the rate question is not answered. */
export function agreedRate(terms: RateAnswer, modelRate: number | null): number | null {
  if (terms.rateKind === 'model') {
    return modelRate;
  }

  if (terms.rateKind === 'other') {
    const amount = Number(terms.otherRate);
    return terms.otherRate !== '' && amount > 0 ? amount : null;
  }

  return null;
}

/** What is wrong with the answer: nothing chosen, or another rate with no amount. */
export interface RateErrors {
  choice?: string;
  amount?: string;
}

/** What a save finds wrong with the answer to the rate question; nothing once it is answered. */
export function rateErrors(answer: RateAnswer, modelRate: number): RateErrors {
  return {
    choice: answer.rateKind ? undefined : t('issue.rateMissing'),
    amount: answer.rateKind === 'other' && agreedRate(answer, modelRate) === null ? t('issue.otherMissing') : undefined,
  };
}

/**
 * The step to show: the one the address asks for, unless a step before it is not done, which is
 * then shown instead. So a reload on «بررسی و صدور», which loses what was typed, lands on the count,
 * and nothing can be issued from an address alone. Opened from an order's page, an address with no
 * part goes back to the first step, which says so: there is no step that asks for the job.
 */
export function shownStep(
  address: IssueAddress,
  done: { count: boolean; rate: boolean },
  way: Way = 'contractor',
): Step {
  if (!address.contractor) {
    return 'who';
  }

  if (!address.order || !address.part) {
    return way === 'order' ? 'who' : 'job';
  }

  if ((address.step !== 'rate' && address.step !== 'check') || !done.count) {
    return 'count';
  }

  return address.step === 'rate' || !done.rate ? 'rate' : 'check';
}

/** The step before, where «بازگشت به گام قبل» goes; none before the first. */
export function stepBefore(step: Step, way: Way = 'contractor'): Step | null {
  const inOrder = stepsOf(way);
  const index = inOrder.indexOf(step);
  return index > 0 ? inOrder[index - 1]! : null;
}

/** The refusals answered on a step before the last, because the choice made there no longer holds. */
const refusedOn: Readonly<Record<string, Step>> = {
  'production.rate_changed': 'rate',
  'production.quantity_over_remaining': 'count',
  'production.work_quantity_invalid': 'count',
  'production.due_date_past': 'count',
  'production.order_closed': 'job',
  'production.order_not_found': 'job',
  'production.part_not_found': 'job',
  'production.part_inside': 'job',
  'production.part_inactive': 'job',
  'production.part_rate_missing': 'job',
  'production.contractor_stage_missing': 'job',
  'production.contractor_inactive': 'job',
  'production.contractor_not_found': 'who',
};

/**
 * The step an API refusal of the issue takes the operator back to, where the choice that no
 * longer holds is made again; any other refusal stays on «بررسی و صدور». Opened from an order's page
 * there is no step of jobs: the first step reads the order again and says why the part cannot be
 * given, or offers someone else, and a rate missing since is said by the rate step.
 */
export function refusalStep(code: string, way: Way = 'contractor'): Step {
  const step = refusedOn[code] ?? 'check';
  if (way === 'contractor' || step !== 'job') {
    return step;
  }

  return code === 'production.part_rate_missing' ? 'rate' : 'who';
}

/** The longest count of pieces typed, up to 9,999,999: more than any order of the workshop holds. */
export const countLength = 7;

/** The pieces sent back for rework that are still with him, over his open work orders. */
export const reworkOf = (open: readonly { reworkOutstanding: number }[]) =>
  open.reduce((sum, workOrder) => sum + workOrder.reworkOutstanding, 0);

/** «تنه، ۱۰۱ · کوله شهری»: one part of one model, as a job reads. */
export const jobTitle = (part: { name: string }, model: { number: number; name: string }) =>
  t('issue.job', { part: part.name, model: modelTitle(model) });
