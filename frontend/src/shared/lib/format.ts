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
