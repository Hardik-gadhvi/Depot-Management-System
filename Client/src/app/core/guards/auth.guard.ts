import { inject } from '@angular/core';
import { CanActivateFn, Router, UrlTree } from '@angular/router';

import { AuthStateService } from '../auth/auth-state.service';

/**
 * Blocks the shell for callers without a live session and remembers where they
 * were heading so sign-in can return them there.
 *
 * By the time this runs, the APP_INITIALIZER has already attempted a silent
 * refresh, so an unauthenticated result here means there was no usable refresh
 * cookie — not merely that the page was reloaded.
 *
 * A routing convenience, not a security control: the API authorises every
 * request independently.
 */
export const authGuard: CanActivateFn = (_route, state): boolean | UrlTree => {
  const authState = inject(AuthStateService);
  const router = inject(Router);

  if (authState.isAuthenticated()) {
    return true;
  }

  return router.createUrlTree(['/auth/login'], {
    queryParams: { returnUrl: state.url }
  });
};

/** Keeps a signed-in user off the login page. */
export const guestGuard: CanActivateFn = (): boolean | UrlTree => {
  const authState = inject(AuthStateService);
  const router = inject(Router);

  return authState.isAuthenticated() ? router.createUrlTree(['/dashboard']) : true;
};

/**
 * Restricts a route to specific roles.
 *
 * Sends an authorised-but-wrong-role user to the dashboard rather than the login
 * page: they are signed in perfectly well, so bouncing them to sign-in would be
 * both confusing and useless.
 */
export function roleGuard(...roles: readonly string[]): CanActivateFn {
  return (): boolean | UrlTree => {
    const authState = inject(AuthStateService);
    const router = inject(Router);

    if (!authState.isAuthenticated()) {
      return router.createUrlTree(['/auth/login']);
    }

    return authState.hasAnyRole(roles) ? true : router.createUrlTree(['/dashboard']);
  };
}
