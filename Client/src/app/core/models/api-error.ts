/**
 * Mirrors `Core.Common.ApiErrorResponse`. Every non-2xx response from the API
 * uses this shape, so the client has exactly one error model to parse.
 */
export interface ApiError {
  success: false;
  message: string;
  errors: string[];
  /** Correlates with the server log entry. Show this on unexpected failures. */
  traceId: string;
}

export function isApiError(value: unknown): value is ApiError {
  return (
    typeof value === 'object' &&
    value !== null &&
    'success' in value &&
    'message' in value &&
    'traceId' in value
  );
}
