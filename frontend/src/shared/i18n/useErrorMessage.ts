import { useCallback } from 'react';
import { useTranslation } from 'react-i18next';
import { ApiError, UNEXPECTED_ERROR_CODE } from '@/shared/api/ApiError';
import { resources } from './i18n';

type ErrorCode = keyof (typeof resources)['de']['errors'];

function isKnownErrorCode(code: string): code is ErrorCode {
  return Object.hasOwn(resources.de.errors, code);
}

/** Translates an error code (backend code or frontend validation code) via the `errors` namespace. */
export function useErrorCodeMessage(): (code: string) => string {
  const { t } = useTranslation('errors');

  return useCallback(
    (code: string) => t(isKnownErrorCode(code) ? code : UNEXPECTED_ERROR_CODE),
    [t],
  );
}

/** Translates any thrown error into a user-facing message via the `errors` namespace (keys = backend codes). */
export function useErrorMessage(): (error: unknown) => string {
  const translateCode = useErrorCodeMessage();

  return useCallback(
    (error: unknown) =>
      translateCode(error instanceof ApiError ? error.code : UNEXPECTED_ERROR_CODE),
    [translateCode],
  );
}
