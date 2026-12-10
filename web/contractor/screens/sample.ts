// The sample data the app's screenshots are taken with (ADR 0028, ADR 0049). Made up, like the
// workshop's own words but no real person. Typed by the app's contract, so a change to the API that
// these answers no longer fit fails the type check.
import type { components } from '../src/shared/api/schema';

type Schemas = components['schemas'];

/** A fixed id per sample record, so the addresses in the tests stay the same. */
const id = (n: number) => `00000000-0000-4000-8000-${String(n).padStart(12, '0')}`;

/** The frozen moment of every screenshot: Wednesday 1405/09/04, ten in the morning in Tehran. */
export const now = new Date('2026-11-25T06:30:00Z');

export const mobile = '09120000101';

export const contractor: Schemas['UserSummary'] = { id: id(1), fullName: 'حسن رضایی', role: 'contractor' };

export const session: Schemas['SessionResponse'] = {
  accessToken: 'screens-sample-token',
  accessTokenExpiresAt: '2026-11-25T06:40:00Z',
  user: contractor,
};

const workOrder = (number: number, more: Partial<Schemas['OwnWorkOrder']>): Schemas['OwnWorkOrder'] => ({
  id: id(100 + number),
  number,
  productionOrderNumber: 14,
  modelNumber: 14,
  modelName: 'کولهٔ مدرسه',
  part: 'دسته',
  stage: 'دوخت',
  quantity: 60,
  rate: 120000,
  issuedAt: '2026-11-18T07:00:00Z',
  dueOn: '2026-11-30',
  isLate: false,
  accepted: 0,
  rejected: 0,
  outstanding: 60,
  reworkOutstanding: 0,
  takenBack: 0,
  isCancelled: false,
  settlementNumber: null,
  ...more,
});

/** His work, the newest first as the API sends it: a late one, one with rework, a fresh one, and three done. */
export const work: Schemas['OwnWork'] = {
  workOrders: [
    workOrder(36, {
      part: 'بدنه',
      modelNumber: 9,
      modelName: 'کیف دستی چرم',
      quantity: 40,
      outstanding: 40,
      dueOn: '2026-12-06',
      rate: 250000,
      issuedAt: '2026-11-24T08:00:00Z',
    }),
    workOrder(33, {
      quantity: 80,
      accepted: 60,
      outstanding: 20,
      reworkOutstanding: 5,
      dueOn: '2026-11-27',
      issuedAt: '2026-11-19T08:00:00Z',
    }),
    workOrder(31, { accepted: 60, outstanding: 0, settlementNumber: 3 }),
    workOrder(28, {
      part: 'جیب جلو',
      quantity: 50,
      accepted: 20,
      outstanding: 30,
      dueOn: '2026-11-22',
      isLate: true,
      issuedAt: '2026-11-12T08:00:00Z',
    }),
    workOrder(25, { outstanding: 0, takenBack: 60, isCancelled: true }),
    workOrder(22, { accepted: 58, rejected: 2, outstanding: 0, settlementNumber: 2 }),
  ],
};

/** Nothing with him: every work order back. */
export const workDone: Schemas['OwnWork'] = { workOrders: work.workOrders.filter((each) => each.outstanding === 0) };

const account = (balance: number): Schemas['OwnAccount'] => ({ balance, entries: [], settlements: [] });

/** The workshop owes him, as the account's own reading says; the home reads only the balance. */
export const owed = account(12_480_000);
/** An advance larger than the work checked so far. */
export const owes = account(-3_500_000);
export const even = account(0);
