import { fillDays, niceMax } from './day-chart';

describe('fillDays', () => {
  it('adds the days with no prints between the first and the last', () => {
    const days = fillDays([
      { date: '2026-11-29', printed: 3, failed: 0 },
      { date: '2026-12-02', printed: 1, failed: 1 },
    ]);
    expect(days.map((d) => d.date)).toEqual([
      '2026-11-29',
      '2026-11-30',
      '2026-12-01',
      '2026-12-02',
    ]);
    expect(days[1]).toEqual({ date: '2026-11-30', printed: 0, failed: 0 });
    expect(days[3]).toEqual({ date: '2026-12-02', printed: 1, failed: 1 });
  });

  it('stretches to the asked period when one is given', () => {
    const days = fillDays(
      [{ date: '2026-12-02', printed: 1, failed: 0 }],
      '2026-12-01',
      '2026-12-04',
    );
    expect(days.map((d) => d.printed)).toEqual([0, 1, 0, 0]);
  });

  it('is empty with nothing to show', () => {
    expect(fillDays([])).toEqual([]);
    expect(fillDays([], '2026-12-05', '2026-12-01')).toEqual([]);
  });
});

describe('niceMax', () => {
  it('rounds up to a readable top of scale', () => {
    expect(niceMax(0)).toBe(4);
    expect(niceMax(15)).toBe(20);
    expect(niceMax(20)).toBe(20);
    expect(niceMax(33)).toBe(40);
    expect(niceMax(480)).toBe(500);
  });
});
