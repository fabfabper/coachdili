/** Mirrors the backend Client phone rule (docs/domain.md §4.1): E.164 or common formats, 5–15 digits, max 32 chars. */
export const PHONE_MAX_LENGTH = 32;

const phonePattern = /^\+?[0-9][0-9 ()\-/]*$/;

export function isValidPhone(value: string): boolean {
  const digits = value.replace(/\D/g, '').length;
  return (
    value.length <= PHONE_MAX_LENGTH && phonePattern.test(value) && digits >= 5 && digits <= 15
  );
}

/** For `tel:` links: digits and a leading `+` only. */
export function telHref(phone: string): string {
  return `tel:${phone.replace(/[^\d+]/g, '')}`;
}
