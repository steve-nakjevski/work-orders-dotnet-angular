import { HttpErrorResponse } from '@angular/common/http';

/** What the pages need from a failed request. Status 0 means the server gave no answer. */
export interface ApiError {
  status: number;
  code: string | null;
  /** What the server says about a refused change, in words for the user. */
  message: string | null;
  fieldErrors: Record<string, string[]>;
  retryAfterSeconds: number | null;
}

/**
 * A request for a file gets every answer as a file, also the problem of a refused one.
 * This reads the problem out of it first.
 */
export async function apiErrorOfFile(error: unknown): Promise<ApiError> {
  if (!(error instanceof HttpErrorResponse) || !(error.error instanceof Blob)) {
    return apiErrorOf(error);
  }

  const problem = await error.error.text().then(
    (text) => asJson(text),
    () => null,
  );
  return apiErrorOf(
    new HttpErrorResponse({ error: problem, headers: error.headers, status: error.status }),
  );
}

function asJson(text: string): unknown {
  try {
    return JSON.parse(text);
  } catch {
    return null;
  }
}

export function apiErrorOf(error: unknown): ApiError {
  if (!(error instanceof HttpErrorResponse)) {
    return { status: 0, code: null, message: null, fieldErrors: {}, retryAfterSeconds: null };
  }

  const problem: { code?: unknown; detail?: unknown; errors?: unknown } =
    typeof error.error === 'object' && error.error !== null ? error.error : {};
  const seconds = Number(error.headers.get('Retry-After'));

  return {
    status: error.status,
    code: typeof problem.code === 'string' ? problem.code : null,
    message: typeof problem.detail === 'string' ? problem.detail : null,
    fieldErrors:
      typeof problem.errors === 'object' && problem.errors !== null
        ? (problem.errors as Record<string, string[]>)
        : {},
    retryAfterSeconds: Number.isFinite(seconds) && seconds > 0 ? seconds : null,
  };
}
