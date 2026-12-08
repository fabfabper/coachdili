import { describe, expect, it } from 'vitest';
import { formatMoney, todayIn } from './format';

describe('formatMoney', () => {
  // Intl separates the code and the amount with a non-breaking space.
  it('uses Swiss German and British English conventions with the currency code', () => {
    expect(formatMoney({ amount: 1200.5, currency: 'CHF' }, 'de')).toBe('CHF\u00a01’200.50');
    expect(formatMoney({ amount: 1200.5, currency: 'CHF' }, 'en')).toBe('CHF\u00a01,200.50');
  });

  it('always uses ’ as the Swiss thousands separator, whatever the ICU version produces', () => {
    expect(formatMoney({ amount: 1234567, currency: 'CHF' }, 'de')).toBe('CHF\u00a01’234’567.00');
  });
});

describe('todayIn', () => {
  it('returns the date in the given time zone', () => {
    const lateEveningUtc = new Date('2026-12-31T23:30:00Z');

    expect(todayIn('Europe/Zurich', lateEveningUtc)).toBe('2027-01-01');
    expect(todayIn('UTC', lateEveningUtc)).toBe('2026-12-31');
  });
});
