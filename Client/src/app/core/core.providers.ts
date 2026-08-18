import { APP_INITIALIZER, EnvironmentProviders, Provider, makeEnvironmentProviders } from '@angular/core';

import { AuthService } from './services/auth.service';

/**
 * Restores the session before the first route resolves.
 *
 * The access token lives in memory, so every reload starts signed out. This
 * trades the refresh cookie for a fresh token during bootstrap, which is what
 * stops the guard bouncing a legitimately signed-in user to the login page.
 */
function initializeAuth(authService: AuthService): () => Promise<void> {
  return () => authService.restoreSession();
}

export const coreProviders: (Provider | EnvironmentProviders)[] = [
  makeEnvironmentProviders([
    {
      provide: APP_INITIALIZER,
      multi: true,
      useFactory: initializeAuth,
      deps: [AuthService]
    }
  ])
];
