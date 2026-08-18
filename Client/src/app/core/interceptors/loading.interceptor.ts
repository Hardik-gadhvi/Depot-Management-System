import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { finalize } from 'rxjs';

import { LoadingService } from '../services/loading.service';
import { isAuthEndpoint } from './auth.interceptor';

/**
 * Counts in-flight requests for the shell's progress indicator.
 *
 * The silent refresh is excluded: it fires during bootstrap and again whenever a
 * token expires, and showing a progress bar for something the user did not ask
 * for makes the app look busy at random.
 *
 * `finalize` rather than tap/catchError so the count is released on success,
 * failure and cancellation alike — an aborted request that never decremented
 * would leave the bar running forever.
 */
export const loadingInterceptor: HttpInterceptorFn = (req, next) => {
  if (isAuthEndpoint(req.url)) {
    return next(req);
  }

  const loading = inject(LoadingService);
  loading.start();

  return next(req).pipe(finalize(() => loading.stop()));
};
