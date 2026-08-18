import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { Observable, catchError, from, switchMap, throwError } from 'rxjs';

import { ApiError, isApiError } from '../models/api-error';

/**
 * Normalises every transport failure into the API's `ApiError` contract, so no
 * component has to know whether a failure came from the server, the network, or
 * a proxy.
 *
 * Registered first in the chain, which puts it last on the response path — it
 * runs after the refresh interceptor has had its chance to see the raw 401.
 */
export const errorInterceptor: HttpInterceptorFn = (req, next) =>
  next(req).pipe(
    catchError((error: unknown) => {
      // A request made with responseType 'blob' gets its *error* body as a Blob
      // too, so the JSON envelope inside it never reaches isApiError and the user
      // is told "something went wrong" instead of what actually happened. Reading
      // it is asynchronous, hence the switch into an observable.
      if (error instanceof HttpErrorResponse && error.error instanceof Blob) {
        return fromBlobError(error);
      }

      return throwError(() => toApiError(error));
    })
  );

function fromBlobError(error: HttpErrorResponse): Observable<never> {
  // HttpErrorResponse types `error` as any, so the Blob is named explicitly —
  // otherwise from() widens the promise to unknown and the parse below is untyped.
  const body = error.error as Blob;

  return from(body.text()).pipe(
    switchMap((text: string) => {
      try {
        const parsed: unknown = JSON.parse(text);

        if (isApiError(parsed)) {
          return throwError(() => parsed);
        }
      } catch {
        // Not JSON — fall through to the status-based message below.
      }

      return throwError(() => toApiError(new HttpErrorResponse({ status: error.status })));
    })
  );
}

function toApiError(error: unknown): ApiError {
  if (isApiError(error)) {
    return error;
  }

  if (!(error instanceof HttpErrorResponse)) {
    return fallback('Something went wrong. Please try again.');
  }

  if (isApiError(error.error)) {
    return error.error;
  }

  // status 0 means the request never reached the server.
  if (error.status === 0) {
    return fallback('Unable to reach the server. Check your connection and try again.');
  }

  if (error.status === 403) {
    return fallback('You do not have permission to perform this action.');
  }

  return fallback('Something went wrong. Please try again.');
}

function fallback(message: string): ApiError {
  return { success: false, message, errors: [], traceId: '' };
}
