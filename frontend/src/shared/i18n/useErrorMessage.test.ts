import { renderHook } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { ApiError } from '@/shared/api/ApiError';
import { i18n } from './i18n';
import { useErrorMessage } from './useErrorMessage';

describe('useErrorMessage', () => {
  it('translates the backend error code of an ApiError', () => {
    const { result } = renderHook(() => useErrorMessage());

    expect(result.current(new ApiError(409, { code: 'Common.ConcurrencyConflict' }))).toBe(
      'Die Daten wurden inzwischen geändert. Bitte lade die Seite neu.',
    );
  });

  it('uses the active language', async () => {
    await i18n.changeLanguage('en');
    const { result } = renderHook(() => useErrorMessage());

    expect(result.current(new ApiError(429, { code: 'Common.RateLimited' }))).toBe(
      'Too many requests. Please wait a moment and try again.',
    );
  });

  it.each([
    ['an unknown error code', new ApiError(422, { code: 'Something.New' })],
    ['an error that is not an ApiError', new TypeError('Failed to fetch')],
  ])('falls back to the generic message for %s', (_, error) => {
    const { result } = renderHook(() => useErrorMessage());

    expect(result.current(error)).toBe(
      'Ein unerwarteter Fehler ist aufgetreten. Bitte versuche es nochmals.',
    );
  });
});
