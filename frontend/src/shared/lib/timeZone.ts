/** Offset (ms) of `timeZone` from UTC at the given instant. */
function offsetAt(timeZone: string, instant: number): number {
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone,
    hourCycle: 'h23',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
  }).formatToParts(new Date(instant));
  const get = (type: Intl.DateTimeFormatPartTypes) =>
    Number(parts.find((part) => part.type === type)?.value);
  const wallClockAsUtc = Date.UTC(
    get('year'),
    get('month') - 1,
    get('day'),
    get('hour'),
    get('minute'),
    get('second'),
  );
  return wallClockAsUtc - (instant - (instant % 1000));
}

/**
 * The instant at which the wall-clock time `date` (`yyyy-MM-dd`) `time` (`HH:mm`) occurs in `timeZone`
 * (e.g. the practice time zone, whatever the browser's zone is). Times skipped by a DST change resolve to the
 * instant one offset-change later.
 */
export function zonedDateTimeToDate(date: string, time: string, timeZone: string): Date {
  const [year = 0, month = 1, day = 1] = date.split('-').map(Number);
  const [hour = 0, minute = 0] = time.split(':').map(Number);
  const wallClockAsUtc = Date.UTC(year, month - 1, day, hour, minute);
  const guess = wallClockAsUtc - offsetAt(timeZone, wallClockAsUtc);
  return new Date(wallClockAsUtc - offsetAt(timeZone, guess));
}

/** `yyyy-MM-dd` plus `days` calendar days. */
export function addDays(date: string, days: number): string {
  const [year = 0, month = 1, day = 1] = date.split('-').map(Number);
  return new Date(Date.UTC(year, month - 1, day + days)).toISOString().slice(0, 10);
}
