import { describe, expect, it } from 'vitest';
import { defaultStage, sideOf, withSide, type SidedPart } from './parts';

const sewing = { id: 'sewing', isActive: true };
const handles = { id: 'handles', isActive: true };
const retired = { id: 'retired', isActive: false };

const outside = (id: string, stage = sewing, isActive = true): SidedPart => ({ id, place: 'outside', isActive, stage });
const inside = (id: string): SidedPart => ({ id, place: 'inside', isActive: true, stage: null });

const ids = (parts: readonly SidedPart[]) => parts.map((part) => part.id);

describe('sideOf and withSide', () => {
  const parts = [outside('body'), outside('handle'), inside('ironing'), inside('packing')];

  it('splits the parts by side, each in the order the API listed it', () => {
    expect(ids(sideOf(parts, 'outside'))).toEqual(['body', 'handle']);
    expect(ids(sideOf(parts, 'inside'))).toEqual(['ironing', 'packing']);
  });

  it('puts a reordered side back with the other side untouched, outside first', () => {
    const insideDragged = withSide(parts, 'inside', [inside('packing'), inside('ironing')]);
    expect(ids(insideDragged)).toEqual(['body', 'handle', 'packing', 'ironing']);

    const outsideDragged = withSide(parts, 'outside', [outside('handle'), outside('body')]);
    expect(ids(outsideDragged)).toEqual(['handle', 'body', 'ironing', 'packing']);
  });
});

describe('defaultStage', () => {
  const active = [sewing, handles];

  it('offers nothing for a model with no outside part, so the first kind of work is picked', () => {
    expect(defaultStage([inside('ironing')], active)).toBeUndefined();
  });

  it('offers the kind of work of the last active outside part', () => {
    expect(defaultStage([outside('body'), outside('handle', handles), inside('ironing')], active)).toBe('handles');
  });

  it('skips a switched-off part and a deactivated stage', () => {
    expect(defaultStage([outside('body'), outside('pocket', handles, false)], active)).toBe('sewing');
    expect(defaultStage([outside('body'), outside('strap', retired)], active)).toBe('sewing');
    expect(defaultStage([outside('strap', retired)], active)).toBeUndefined();
  });
});
