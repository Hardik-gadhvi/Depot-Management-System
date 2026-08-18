import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { BehaviorSubject, catchError, filter, switchMap, take, throwError } from 'rxjs';

import { environment } from '../../../environments/environment';
import { AuthStateService } from '../auth/auth-state.service';
import { AuthService } from '../services/auth.service';
import { isAuthEndpoint } from './auth.interceptor';

/**
 * Shared across every in-flight request so that N concurrent 401s trigger one
 * refresh, not N. Null means "no refresh running"; a string is the new token.
 *
 * Module-level rather than service state because interceptors are functions —
 * this is the whole coordination point, and keeping it in one place is what
 * makes the loop protection auditable.
 */
let refreshInFlight = false;
const refreshedToken$ = new BehaviorSubject<string | null>(null);

/**
 * On a 401, attempts exactly one silent refresh and replays the request.
 *
 * Loop protection comes from three rules:
 *   1. /api/auth/* is never retried — a failing refresh must not trigger a refresh.
 *   2. A request that already carried a token and still got 401 after a refresh
 *      is not retried again; the shared flag ensures one refresh per burst.
 *   3. If the refresh itself fails, the session is cleared and the user is sent
 *      to sign-in, which terminates the chain.
 */
export const refreshInterceptor: HttpInterceptorFn = (req, next) => {
  const authService = inject(AuthService);
  const authState = inject(AuthStateService);
  const router = inject(Router);

  // Rule 1.
  if (isAuthEndpoint(req.url) || !req.url.startsWith(environment.apiBaseUrl)) {
    return next(req);
  }

  return next(req).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401) {
        return throwError(() => error);
      }

      if (refreshInFlight) {
        // Rule 2: wait for the refresh already running, then replay once.
        return refreshedToken$.pipe(
          filter((token): token is string => token !== null),
          take(1),
          switchMap(() => next(req))
        );
      }

      refreshInFlight = true;
      refreshedToken$.next(null);

      return authService.refresh().pipe(
        switchMap(response => {
          refreshInFlight = false;
          refreshedToken$.next(response.accessToken);

          return next(req);
        }),
        catchError((refreshError: unknown) => {
          // Rule 3.
          refreshInFlight = false;
          authState.clear();

          router.navigate(['/auth/login'], {
            queryParams: { returnUrl: router.url }
          });

          return throwError(() => refreshError);
        })
      );
    })
  );
};
