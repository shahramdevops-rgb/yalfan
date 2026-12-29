import { describe, expect, it } from 'vitest';
import { inOrder, needsWords, type ExpenseCategory } from './categories';

const category = (name: string, kind: ExpenseCategory['kind'] = 'expense'): ExpenseCategory => ({
  id: name,
  name,
  kind,
  isActive: true,
  reminderDay: null,
  remindedSince: null,
});

describe('the expense categories', () => {
  it('are in the order of the alphabet, the two that are no ordinary expense last', () => {
    const all = [
      category('برداشت شخصی', 'personal'),
      category('متفرقه', 'other'),
      category('تعمیر چرخ'),
      category('پول چای'),
      category('اجاره'),
    ];
    expect(inOrder(all).map(({ name }) => name)).toEqual(['اجاره', 'پول چای', 'تعمیر چرخ', 'متفرقه', 'برداشت شخصی']);
    // The list it was given is left as it was.
    expect(all[0]!.name).toBe('برداشت شخصی');
  });

  it('say enough by themselves, but for the one that says nothing', () => {
    expect((['expense', 'other', 'personal'] as const).map((kind) => needsWords({ kind }))).toEqual([
      false,
      true,
      false,
    ]);
  });
});
