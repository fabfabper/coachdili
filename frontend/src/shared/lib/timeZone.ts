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

/** The wall-clock date (`yyyy-MM-dd`) and time (`HH:mm`) of an instant in `timeZone`. */
export function toZonedDateTime(iso: string, timeZone: string): { date: string; time: string } {
  const parts = new Intl.DateTimeFormat('en-CA', {
    timeZone,
    hourCycle: 'h23',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
  }).formatToParts(new Date(iso));
  const get = (type: Intl.DateTimeFormatPartTypes) =>
    parts.find((part) => part.type === type)?.value ?? '';
  return {
    date: `${get('year')}-${get('month')}-${get('day')}`,
    time: `${get('hour')}:${get('minute')}`,
  };
}

/** The Monday (ISO week start) of the week containing `date` (`yyyy-MM-dd`). */
export function startOfWeek(date: string): string {
  const [year = 0, month = 1, day = 1] = date.split('-').map(Number);
  const dayOfWeek = new Date(Date.UTC(year, month - 1, day)).getUTCDay();
  return addDays(date, -((dayOfWeek + 6) % 7));
}

/** Whether `value` is a real calendar date in `yyyy-MM-dd` format. */
export function isIsoDate(value: string | null | undefined): value is string {
  return (
    typeof value === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(value) && addDays(value, 0) === value
  );
}
