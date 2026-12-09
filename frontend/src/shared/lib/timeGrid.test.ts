import { describe, expect, it } from 'vitest';
import { layoutDay, visibleHours } from './timeGrid';

const zurich = 'Europe/Zurich';
const item = (id: string, start: string, end: string) => ({ id, start, end });
const summary = (placed: ReturnType<typeof layoutDay>) =>
  placed.map(({ item: { id }, startMinute, endMinute, column, columns }) => ({
    id,
    startMinute,
    endMinute,
    column,
    columns,
  }));

describe('layoutDay', () => {
  it('puts overlapping items side by side and keeps separate clusters full width', () => {
    // Winter: Zurich = UTC+1.
    const placed = layoutDay(
      [
        item('a', '2026-12-09T08:00:00Z', '2026-12-09T09:00:00Z'), // 09:00–10:00
        item('b', '2026-12-09T08:30:00Z', '2026-12-09T09:30:00Z'), // 09:30–10:30
        item('c', '2026-12-09T09:00:00Z', '2026-12-09T09:30:00Z'), // 10:00–10:30, reuses a's column
        item('d', '2026-12-09T13:00:00Z', '2026-12-09T14:00:00Z'), // 14:00–15:00, alone
      ],
      '2026-12-09',
      zurich,
    );

    expect(summary(placed)).toEqual([
      { id: 'a', startMinute: 540, endMinute: 600, column: 0, columns: 2 },
      { id: 'b', startMinute: 570, endMinute: 630, column: 1, columns: 2 },
      { id: 'c', startMinute: 600, endMinute: 630, column: 0, columns: 2 },
      { id: 'd', startMinute: 840, endMinute: 900, column: 0, columns: 1 },
    ]);
  });

  it('clips items crossing midnight and ignores items of other days', () => {
    const items = [
      item('late', '2026-12-09T22:30:00Z', '2026-12-10T00:30:00Z'), // 23:30–01:30
      item('other', '2026-12-11T08:00:00Z', '2026-12-11T09:00:00Z'),
      item('untilMidnight', '2026-12-08T22:00:00Z', '2026-12-08T23:00:00Z'), // 23:00–00:00 the day before
    ];

    expect(summary(layoutDay(items, '2026-12-09', zurich))).toEqual([
      { id: 'late', startMinute: 1410, endMinute: 1440, column: 0, columns: 1 },
    ]);
    expect(summary(layoutDay(items, '2026-12-10', zurich))).toEqual([
      { id: 'late', startMinute: 0, endMinute: 90, column: 0, columns: 1 },
    ]);
  });

  it('uses wall-clock times on the days the clocks change', () => {
    // 2027-03-28: 02:00 → 03:00; 2027-10-31: 03:00 → 02:00.
    expect(
      summary(
        layoutDay(
          [item('spring', '2027-03-28T01:00:00Z', '2027-03-28T02:00:00Z')],
          '2027-03-28',
          zurich,
        ),
      ),
    ).toEqual([{ id: 'spring', startMinute: 180, endMinute: 240, column: 0, columns: 1 }]);
    expect(
      summary(
        layoutDay(
          [item('autumn', '2027-10-31T03:00:00Z', '2027-10-31T04:00:00Z')],
          '2027-10-31',
          zurich,
        ),
      ),
    ).toEqual([{ id: 'autumn', startMinute: 240, endMinute: 300, column: 0, columns: 1 }]);
  });
});

describe('visibleHours', () => {
  it('widens the default range to fit early and late items', () => {
    expect(visibleHours([], { from: 7, to: 20 })).toEqual({ from: 7, to: 20 });
    expect(
      visibleHours(
        [
          { startMinute: 330, endMinute: 390 },
          { startMinute: 1230, endMinute: 1290 },
        ],
        { from: 7, to: 20 },
      ),
    ).toEqual({ from: 5, to: 22 });
  });
});
