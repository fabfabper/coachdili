import { useCallback } from 'react';
import { useTranslation } from 'react-i18next';
import { ApiError, UNEXPECTED_ERROR_CODE } from '@/shared/api/ApiError';
import { resources } from './i18n';

type ErrorCode = keyof (typeof resources)['de']['errors'];

function isKnownErrorCode(code: string): code is ErrorCode {
  return Object.hasOwn(resources.de.errors, code);
}

/** Translates any thrown error into a user-facing message via the `errors` namespace (keys = backend codes). */
export function useErrorMessage(): (error: unknown) => string {
  const { t } = useTranslation('errors');

  return useCallback(
    (error: unknown) => {
      const code = error instanceof ApiError ? error.code : UNEXPECTED_ERROR_CODE;
      return t(isKnownErrorCode(code) ? code : UNEXPECTED_ERROR_CODE);
    },
    [t],
  );
}
