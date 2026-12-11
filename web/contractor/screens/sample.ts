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

/**
 * His work, the newest first as the API sends it: a late one, one with rework and pieces taken back,
 * a fresh one, and three done (settled, cancelled, settled with a piece beyond repair).
 */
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
      takenBack: 10,
      outstanding: 10,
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

const entry = (n: number, more: Partial<Schemas['OwnLedgerEntry']>): Schemas['OwnLedgerEntry'] => ({
  id: id(900 + n),
  kind: 'credit',
  amount: 0,
  recordedAt: '2026-11-21T09:00:00Z',
  reverses: null,
  reversedBy: null,
  reason: null,
  payLine: null,
  transfer: null,
  workOrder: null,
  ...more,
});

/** What a check of a work order paid: its good pieces × the work order's rate, credited when it was saved. */
const paid = (n: number, workOrderNumber: number, delivery: number, pieces: number, recordedAt: string) =>
  entry(n, {
    kind: 'work',
    amount: pieces * 120_000,
    recordedAt,
    payLine: {
      workOrderId: id(100 + workOrderNumber),
      workOrderNumber,
      deliveryNumber: delivery,
      pieces,
      rate: 120_000,
    },
  });

const maskedIban = 'IR** **** **** **** **** **10 01';

/**
 * His account, as the API reads it, the oldest first: the work his checks paid (the rows below), an
 * advance, settlement 2, its payment, settlement 3, two credits on work order 31, one taken back with the
 * office's reason (10.4c), a check of work order 33 corrected, a deduction and a payment (10.4e).
 */
const entries = [
  paid(10, 22, 1, 58, '2026-11-17T08:00:00Z'),
  entry(11, {
    kind: 'advance',
    amount: -3_000_000,
    recordedAt: '2026-11-17T12:00:00Z',
    transfer: { paidOn: '2026-11-17', maskedIban, bankReference: '884120' },
  }),
  entry(12, {
    kind: 'payment',
    amount: -3_960_000,
    recordedAt: '2026-11-18T11:00:00Z',
    transfer: { paidOn: '2026-11-18', maskedIban, bankReference: '902215' },
  }),
  paid(13, 28, 1, 20, '2026-11-19T08:00:00Z'),
  paid(14, 31, 1, 60, '2026-11-20T08:00:00Z'),
  { ...paid(15, 33, 1, 30, '2026-11-21T08:00:00Z'), reversedBy: id(916) },
  entry(1, {
    amount: 600_000,
    reason: 'نرخ برگهٔ کار را کم نوشته بودیم',
    workOrder: { id: id(131), number: 31 },
  }),
  entry(2, {
    amount: 240_000,
    reason: '۲ تکهٔ سالم را خراب زده بودیم',
    workOrder: { id: id(131), number: 31 },
    reversedBy: id(903),
  }),
  {
    ...paid(16, 33, 2, 30, '2026-11-21T09:15:00Z'),
    amount: -3_600_000,
    reverses: id(915),
    reason: '۵ تکه برای تعمیر بود، همه را سالم زده بودیم',
  },
  paid(17, 33, 3, 25, '2026-11-21T09:16:00Z'),
  entry(3, {
    amount: -240_000,
    reverses: id(902),
    reason: 'دو بار ثبت شده بود',
    recordedAt: '2026-11-22T07:00:00Z',
  }),
  entry(18, {
    kind: 'deduction',
    amount: -320_000,
    reason: 'دو قرقره نخ اضافه از انبار',
    recordedAt: '2026-11-23T09:00:00Z',
  }),
  paid(19, 33, 5, 35, '2026-11-24T08:30:00Z'),
  entry(20, {
    kind: 'payment',
    amount: -4_600_000,
    recordedAt: '2026-11-24T12:00:00Z',
    transfer: { paidOn: '2026-11-24', maskedIban, bankReference: null },
  }),
];

const sum = (each: readonly Schemas['OwnLedgerEntry'][]) => each.reduce((total, one) => total + one.amount, 0);

/** A work order a settlement closed, as its receipt names it. */
const settled = (workOrderNumber: number, pieces: number): Schemas['OwnSettledWorkOrder'] => {
  const { modelNumber, modelName, part, rate } = work.workOrders.find((each) => each.number === workOrderNumber)!;
  return {
    id: id(100 + workOrderNumber),
    number: workOrderNumber,
    modelNumber,
    modelName,
    part,
    pieces,
    rate,
    work: pieces * rate,
  };
};

/** A settlement, its balance added up as the API adds it: every entry recorded at or before its moment. */
const settlement = (number: number, recordedAt: string, workOrders: Schemas['OwnSettledWorkOrder'][]) => ({
  id: id(800 + number),
  number,
  recordedAt,
  work: workOrders.reduce((total, one) => total + one.work, 0),
  balance: sum(entries.filter((each) => each.recordedAt <= recordedAt)),
  workOrders,
});

/** The workshop owes him: two settlements, the last on 1405/08/29, and the entries since. */
export const owed: Schemas['OwnAccount'] = {
  balance: sum(entries),
  entries,
  settlements: [
    settlement(2, '2026-11-18T10:00:00Z', [settled(22, 58)]),
    settlement(3, '2026-11-20T12:00:00Z', [settled(31, 60)]),
  ],
};

/** A newcomer before his first settlement: work checked, and an advance larger than it, so he owes. */
export const start: Schemas['OwnAccount'] = {
  balance: -2_600_000,
  entries: [
    entry(30, {
      kind: 'advance',
      amount: -5_000_000,
      recordedAt: '2026-11-16T12:00:00Z',
      transfer: { paidOn: '2026-11-16', maskedIban, bankReference: '771203' },
    }),
    paid(31, 28, 1, 20, '2026-11-19T08:00:00Z'),
  ],
  settlements: [],
};

/** An advance larger than the work checked so far; the home reads only the balance. */
export const owes: Schemas['OwnAccount'] = { balance: -3_500_000, entries: [], settlements: [] };
export const even: Schemas['OwnAccount'] = { balance: 0, entries: [], settlements: [] };

type Row = Schemas['OwnWorkOrderRow'];

const row = (number: number, more: Partial<Row>): Row => ({
  number,
  kind: 'check',
  accepted: 0,
  rework: 0,
  rejected: 0,
  takenBack: 0,
  recordedAt: '2026-11-20T08:00:00Z',
  reverses: null,
  reversedBy: null,
  reason: null,
  ...more,
});

const rowsOf: Record<number, Row[]> = {
  // A check corrected with the office's reason, pieces sent back for rework, ten taken back from him.
  33: [
    row(1, { accepted: 30, reversedBy: 2, recordedAt: '2026-11-21T08:00:00Z' }),
    row(2, {
      kind: 'reversal',
      accepted: 30,
      reverses: 1,
      reason: '۵ تکه برای تعمیر بود، همه را سالم زده بودیم',
      recordedAt: '2026-11-21T09:15:00Z',
    }),
    row(3, { accepted: 25, rework: 5, recordedAt: '2026-11-21T09:16:00Z' }),
    row(4, { kind: 'move', takenBack: 10, recordedAt: '2026-11-22T10:00:00Z' }),
    row(5, { accepted: 35, recordedAt: '2026-11-24T08:30:00Z' }),
  ],
  31: [row(1, { accepted: 60, recordedAt: '2026-11-20T08:00:00Z' })],
  28: [row(1, { accepted: 20, recordedAt: '2026-11-19T08:00:00Z' })],
  25: [
    row(1, {
      kind: 'cancellation',
      takenBack: 60,
      reason: 'تعداد را اشتباه نوشته بودیم',
      recordedAt: '2026-11-18T09:00:00Z',
    }),
  ],
  22: [row(1, { accepted: 58, rejected: 2, recordedAt: '2026-11-17T08:00:00Z' })],
};

/** Each work order with its rows, as `/app/work-orders/{id}` answers; a fresh one has none. */
export const details: Record<string, Schemas['OwnWorkOrderDetails']> = Object.fromEntries(
  work.workOrders.map((each) => [each.id, { workOrder: each, rows: rowsOf[each.number] ?? [] }]),
);

/** A work order by its number, for the tests' addresses. */
export const workOrderOf = (number: number) => work.workOrders.find((each) => each.number === number)!;
