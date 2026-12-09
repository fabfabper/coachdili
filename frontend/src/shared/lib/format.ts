/** Intl locale per UI language (docs/frontend.md §5): Swiss German conventions, British English. */
export function intlLocale(language: string | undefined): string {
  return language?.startsWith('en') ? 'en-GB' : 'de-CH';
}

/** Formats an ISO date (`yyyy-MM-dd`, no time zone) such as a date of birth. */
export function formatDate(isoDate: string, language: string | undefined): string {
  return new Intl.DateTimeFormat(intlLocale(language), {
    dateStyle: 'medium',
    timeZone: 'UTC',
  }).format(new Date(`${isoDate}T00:00:00Z`));
}

/** Formats an instant in the practice time zone. */
export function formatDateTime(
  iso: string,
  language: string | undefined,
  timeZone: string,
): string {
  return new Intl.DateTimeFormat(intlLocale(language), {
    dateStyle: 'medium',
    timeStyle: 'short',
    timeZone,
  }).format(new Date(iso));
}

/** An amount with its ISO currency, e.g. `CHF 1’200.00` (de-CH) or `CHF 1,200.00` (en-GB). */
export function formatMoney(
  money: { amount: number; currency: string },
  language: string | undefined,
): string {
  const formatted = new Intl.NumberFormat(intlLocale(language), {
    style: 'currency',
    currency: money.currency,
    currencyDisplay: 'code',
  }).format(money.amount);
  // ICU versions differ in the Swiss thousands separator (' or ’); always use ’ so all browsers show the same.
  return formatted.replaceAll("'", '’');
}

/** Today's date (`yyyy-MM-dd`) in the given (practice) time zone. */
export function todayIn(timeZone: string, now: Date = new Date()): string {
  // en-CA formats dates as yyyy-MM-dd.
  return new Intl.DateTimeFormat('en-CA', { timeZone }).format(now);
}

/** The time (e.g. `09:30`) of an instant in the practice time zone. */
export function formatTime(iso: string, language: string | undefined, timeZone: string): string {
  return new Intl.DateTimeFormat(intlLocale(language), {
    timeStyle: 'short',
    timeZone,
  }).format(new Date(iso));
}

/** A calendar day (`yyyy-MM-dd`) with its weekday, e.g. `Mittwoch, 9. Dezember 2026`. */
export function formatDayHeading(isoDate: string, language: string | undefined): string {
  return new Intl.DateTimeFormat(intlLocale(language), {
    dateStyle: 'full',
    timeZone: 'UTC',
  }).format(new Date(`${isoDate}T00:00:00Z`));
}
