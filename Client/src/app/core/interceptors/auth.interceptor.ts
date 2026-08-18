import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';

import { environment } from '../../../environments/environment';
import { AuthStateService } from '../auth/auth-state.service';

/** Matches the header required by the API's RequireCsrfHeaderAttribute. */
export const CSRF_HEADER = 'X-DMS-Client';

export function isAuthEndpoint(url: string): boolean {
  return url.startsWith(`${environment.apiBaseUrl}/auth`);
}

/**
 * Attaches the bearer token, and — for the cookie-backed auth endpoints — the
 * credentials and the custom header the API requires.
 *
 * That header is the CSRF control: a non-simple header forces a CORS preflight,
 * which the API answers against an explicit origin allow-list, so a page on
 * another origin cannot make the call at all.
 */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const authState = inject(AuthStateService);

  const isAuth = isAuthEndpoint(req.url);
  const token = authState.getAccessToken();

  const headers: Record<string, string> = {};

  if (token && !isAuth) {
    headers['Authorization'] = `Bearer ${token}`;
  }

  if (isAuth) {
    headers[CSRF_HEADER] = '1';
  }

  // /api/auth/* is the only path the refresh cookie is scoped to, so it is also
  // the only place credentials need to travel.
  return next(
    req.clone({
      setHeaders: headers,
      withCredentials: isAuth || req.withCredentials
    })
  );
};
