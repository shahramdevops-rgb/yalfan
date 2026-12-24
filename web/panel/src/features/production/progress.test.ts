import { describe, expect, it } from 'vitest';
import {
  countsWith,
  countText,
  formRevision,
  giveProblem,
  keepForm,
  maxCount,
  readCount,
  recordRaised,
  revisionToSend,
  typedCount,
  type PartRow,
} from './progress';

describe('typedCount', () => {
  it('keeps the digits only, Persian or Latin, as Latin digits', () => {
    expect(typedCount('۳۰۰')).toBe('300');
    expect(typedCount('3a0 0')).toBe('300');
  });

  it('keeps as many digits as the largest count has, so a longer number is seen as too large', () => {
    expect(typedCount('123456789')).toBe('12345678');
  });
});

describe('readCount', () => {
  it('reads an emptied box as not typed, which is not 0', () => {
    expect(readCount('')).toEqual({ kind: 'none' });
    expect(readCount('0')).toEqual({ kind: 'count', value: 0 });
  });

  it('reads Persian digits', () => {
    expect(readCount('۲۲۰')).toEqual({ kind: 'count', value: 220 });
  });

  it('takes the largest count and refuses one above it', () => {
    expect(readCount(String(maxCount))).toEqual({ kind: 'count', value: maxCount });
    expect(readCount(String(maxCount + 1))).toEqual({ kind: 'tooLarge' });
  });
});

describe('countsWith', () => {
  it('sends the other count as the order has it, since a count left out is cleared', () => {
    expect(countsWith({ cut: 300, ready: 180 }, 'cut', 310)).toEqual({ cut: 310, ready: 180 });
    expect(countsWith({ cut: 300, ready: null }, 'ready', 120)).toEqual({ cut: 300, ready: 120 });
  });

  it('clears one count and keeps the other', () => {
    expect(countsWith({ cut: 300, ready: 180 }, 'ready', null)).toEqual({ cut: 300, ready: null });
  });
});

describe('countText', () => {
  it('shows a count in Persian digits, and a dash while it is not typed', () => {
    expect(countText(220)).toBe('۲۲۰');
    expect(countText(0)).toBe('۰');
    expect(countText(null)).toBe('—');
  });
});

describe('formRevision', () => {
  it('draws the pieces anew on every revision the counts did not raise', () => {
    expect(formRevision(new Map(), 4)).toBe(4);
  });

  it("keeps the pieces drawn at 2 across the page's own counts, saved twice", () => {
    const kept = keepForm(keepForm(new Map(), 2, 3), 3, 4);

    expect(formRevision(kept, 3)).toBe(2);
    expect(formRevision(kept, 4)).toBe(2);
  });

  it('draws them anew once anything else raised the revision: the pieces saved, or someone else', () => {
    const kept = keepForm(new Map(), 2, 3);

    expect(formRevision(kept, 5)).toBe(5);
    // Counts saved again from 5 keep the form drawn at 5.
    expect(formRevision(keepForm(kept, 5, 6), 6)).toBe(5);
  });

  it('keeps nothing for counts saved with no change', () => {
    const kept = new Map<number, number>();

    expect(keepForm(kept, 3, 3)).toBe(kept);
  });
});

describe('revisionToSend', () => {
  it('sends a change from its own revision when the page saved nothing since', () => {
    expect(revisionToSend(new Map(), 2)).toBe(2);
  });

  it("follows the page's own saves: pieces typed at 2 go from 4 after two counts saved", () => {
    const raised = new Map<number, number>();
    recordRaised(raised, 2, 3);
    recordRaised(raised, 3, 4);

    expect(revisionToSend(raised, 2)).toBe(4);
    expect(revisionToSend(raised, 3)).toBe(4);
  });

  it("does not follow a revision someone else raised: the save goes from the page's last and is refused", () => {
    const raised = new Map<number, number>();
    recordRaised(raised, 2, 3);
    // Someone else took the order to 4; the page loaded it again and saved from 4 to 5.
    recordRaised(raised, 4, 5);

    expect(revisionToSend(raised, 2)).toBe(3);
    expect(revisionToSend(raised, 4)).toBe(5);
  });

  it('keeps nothing for a save that changed nothing, so it never loops', () => {
    const raised = new Map<number, number>();
    recordRaised(raised, 3, 3);

    expect(raised.size).toBe(0);
    expect(revisionToSend(raised, 3)).toBe(3);
  });
});

describe('giveProblem', () => {
  const sewing = { id: 's1', name: 'دوخت', isActive: true };
  const row = (left: number, part: Partial<PartRow['part']> = {}): PartRow => ({
    part: { id: 'p1', name: 'تنه', place: 'outside', stage: sewing, isActive: true, ...part },
    given: 0,
    left,
    out: 0,
    rework: 0,
    late: 0,
    accepted: 0,
    rejected: 0,
  });

  it('lets a part of an open order with pieces left be given out', () => {
    expect(giveProblem({ status: 'open' }, row(1))).toBeNull();
    // A kind of work switched off does not hold back work of an open order (ADR 0003, question 4).
    expect(giveProblem({ status: 'open' }, row(1, { stage: { ...sewing, isActive: false } }))).toBeNull();
  });

  it('says why another cannot, the order first', () => {
    expect(giveProblem({ status: 'closed' }, row(1))).toBe('closed');
    expect(giveProblem({ status: 'open' }, undefined)).toBe('missing');
    expect(giveProblem({ status: 'open' }, row(1, { isActive: false }))).toBe('inactive');
    expect(giveProblem({ status: 'open' }, row(0))).toBe('allGiven');
  });
});
