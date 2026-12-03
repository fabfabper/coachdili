/** RFC 9457 problem details as returned by the backend (docs/api.md §3). */
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  code?: string;
  traceId?: string;
  errors?: Record<string, string[]>;
}

export const UNEXPECTED_ERROR_CODE = 'Common.Unexpected';

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function readErrors(value: unknown): Record<string, string[]> {
  if (!isRecord(value)) {
    return {};
  }
  const errors: Record<string, string[]> = {};
  for (const [field, codes] of Object.entries(value)) {
    if (Array.isArray(codes)) {
      errors[field] = codes.filter((code): code is string => typeof code === 'string');
    }
  }
  return errors;
}

/** A failed API call. `code` is the backend error code, translated via the `errors` i18n namespace. */
export class ApiError extends Error {
  readonly status: number;
  readonly code: string;
  /** Validation errors: camelCase property path → error codes. */
  readonly errors: Record<string, string[]>;
  readonly traceId: string | undefined;

  constructor(status: number, problem: ProblemDetails = {}) {
    const code = problem.code ?? UNEXPECTED_ERROR_CODE;
    super(`API request failed with status ${status} (${code})`);
    this.name = 'ApiError';
    this.status = status;
    this.code = code;
    this.errors = problem.errors ?? {};
    this.traceId = problem.traceId;
  }

  static fromResponse(status: number, body: unknown): ApiError {
    if (!isRecord(body)) {
      return new ApiError(status);
    }
    return new ApiError(status, {
      code: typeof body.code === 'string' ? body.code : undefined,
      traceId: typeof body.traceId === 'string' ? body.traceId : undefined,
      errors: readErrors(body.errors),
    });
  }
}
