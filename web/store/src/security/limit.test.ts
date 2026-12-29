import { describe, expect, it } from 'vitest';
import { createLimit } from './limit';

function limitAt(options: { atOnce?: number; perSecond?: number; most?: number } = {}) {
  const clock = { ms: 1_000_000 };
  return { clock, ...createLimit({ now: () => clock.ms, atOnce: 3, perSecond: 0.5, most: 100, ...options }) };
}

describe('the limit on what one visitor asks for', () => {
  it('lets so many through at once, then says how long to wait', () => {
    const { wait } = limitAt();
    expect([wait('a'), wait('a'), wait('a')]).toEqual([0, 0, 0]);
    expect(wait('a')).toBe(2);
  });

  it('counts each visitor on his own', () => {
    const { wait } = limitAt({ atOnce: 1 });
    expect(wait('a')).toBe(0);
    expect(wait('a')).toBeGreaterThan(0);
    expect(wait('b')).toBe(0);
  });

  it('lets him on again as time passes, a refused try costing him nothing', () => {
    const { clock, wait } = limitAt({ atOnce: 1 });
    wait('a');
    clock.ms += 1_000;
    expect(wait('a')).toBe(1);
    clock.ms += 1_000;
    expect(wait('a')).toBe(0);
  });

  it('never saves up more than he may open at once', () => {
    const { clock, wait } = limitAt({ atOnce: 2 });
    wait('a');
    clock.ms += 3_600_000;
    expect([wait('a'), wait('a')]).toEqual([0, 0]);
    expect(wait('a')).toBeGreaterThan(0);
  });

  it('gives back what came to nothing, and never more than he may have at once', () => {
    const { wait, giveBack } = limitAt({ atOnce: 1 });
    wait('a');
    giveBack('a');
    giveBack('a');
    expect(wait('a')).toBe(0);
    expect(wait('a')).toBeGreaterThan(0);
    giveBack('nobody');
    expect(wait('nobody')).toBe(0);
  });

  it('remembers only so many visitors, forgetting the one seen longest ago', () => {
    const { wait } = limitAt({ atOnce: 1, most: 2 });
    wait('a');
    wait('b');
    // Seen again, so b is now the one seen longest ago.
    expect(wait('a')).toBeGreaterThan(0);
    wait('c');
    expect(wait('a')).toBeGreaterThan(0);
    expect(wait('b')).toBe(0);
  });
});
