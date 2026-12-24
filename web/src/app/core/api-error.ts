import { HttpErrorResponse } from '@angular/common/http';

/** What the pages need from a failed request. Status 0 means the server gave no answer. */
export interface ApiError {
  status: number;
  code: string | null;
  fieldErrors: Record<string, string[]>;
  retryAfterSeconds: number | null;
}

export function apiErrorOf(error: unknown): ApiError {
  if (!(error instanceof HttpErrorResponse)) {
    return { status: 0, code: null, fieldErrors: {}, retryAfterSeconds: null };
  }

  const problem: { code?: unknown; errors?: unknown } =
    typeof error.error === 'object' && error.error !== null ? error.error : {};
  const seconds = Number(error.headers.get('Retry-After'));

  return {
    status: error.status,
    code: typeof problem.code === 'string' ? problem.code : null,
    fieldErrors:
      typeof problem.errors === 'object' && problem.errors !== null
        ? (problem.errors as Record<string, string[]>)
        : {},
    retryAfterSeconds: Number.isFinite(seconds) && seconds > 0 ? seconds : null,
  };
}
