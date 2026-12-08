import { describe, expect, it } from 'vitest';
import { addDays, zonedDateTimeToDate } from './timeZone';

describe('zonedDateTimeToDate', () => {
  it('uses the offset of the given time zone in winter and summer', () => {
    expect(zonedDateTimeToDate('2027-01-15', '08:00', 'Europe/Zurich').toISOString()).toBe(
      '2027-01-15T07:00:00.000Z',
    );
    expect(zonedDateTimeToDate('2027-07-15', '08:00', 'Europe/Zurich').toISOString()).toBe(
      '2027-07-15T06:00:00.000Z',
    );
    expect(zonedDateTimeToDate('2027-07-15', '08:00', 'UTC').toISOString()).toBe(
      '2027-07-15T08:00:00.000Z',
    );
  });

  it('handles the days of the DST changes', () => {
    // 2027-03-28: 02:00 → 03:00 in Zurich; 2027-10-31: 03:00 → 02:00.
    expect(zonedDateTimeToDate('2027-03-28', '00:00', 'Europe/Zurich').toISOString()).toBe(
      '2027-03-27T23:00:00.000Z',
    );
    expect(zonedDateTimeToDate('2027-03-28', '03:00', 'Europe/Zurich').toISOString()).toBe(
      '2027-03-28T01:00:00.000Z',
    );
    expect(zonedDateTimeToDate('2027-10-31', '04:00', 'Europe/Zurich').toISOString()).toBe(
      '2027-10-31T03:00:00.000Z',
    );
  });
});

describe('addDays', () => {
  it('crosses month and year ends', () => {
    expect(addDays('2027-01-31', 1)).toBe('2027-02-01');
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01');
    expect(addDays('2027-03-01', -1)).toBe('2027-02-28');
  });
});
