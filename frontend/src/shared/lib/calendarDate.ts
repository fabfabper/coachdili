/** `yyyy-MM-dd` ↔ local `Date` at midnight, for date pickers that work with local dates (time zone free). */
export function isoDateToLocal(isoDate: string): Date {
  const [year = 0, month = 1, day = 1] = isoDate.split('-').map(Number);
  return new Date(year, month - 1, day);
}

export function localToIsoDate(date: Date): string {
  const pad = (value: number) => String(value).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

/** The first day (`yyyy-MM-01`) of the month containing `isoDate`. */
export function startOfMonth(isoDate: string): string {
  return `${isoDate.slice(0, 7)}-01`;
}

/** The last day of the month containing `isoDate`. */
export function endOfMonth(isoDate: string): string {
  const [year = 0, month = 1] = isoDate.split('-').map(Number);
  return localToIsoDate(new Date(year, month, 0));
}
