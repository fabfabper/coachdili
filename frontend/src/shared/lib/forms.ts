import type { FieldValues, Path, UseFormSetError } from 'react-hook-form';
import { ApiError } from '@/shared/api/ApiError';

/**
 * Maps ProblemDetails validation `errors` (camelCase path → codes) onto form fields. The field message is the
 * error code; render it with `useErrorCodeMessage`. Returns false when no error could be assigned to a field,
 * so the caller shows a form-level message instead.
 */
export function applyServerErrors<TFields extends FieldValues>(
  error: unknown,
  setError: UseFormSetError<TFields>,
  fields: readonly Path<TFields>[],
): boolean {
  if (!(error instanceof ApiError) || error.status !== 400) {
    return false;
  }
  let applied = false;
  for (const field of fields) {
    const code = error.errors[field]?.[0];
    if (code !== undefined) {
      setError(field, { type: 'server', message: code });
      applied = true;
    }
  }
  return applied;
}
