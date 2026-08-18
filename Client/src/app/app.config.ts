import { ApplicationConfig, provideZoneChangeDetection } from '@angular/core';
import {
  PreloadAllModules,
  provideRouter,
  withComponentInputBinding,
  withInMemoryScrolling,
  withPreloading
} from '@angular/router';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideAnimationsAsync } from '@angular/platform-browser/animations/async';

import { routes } from './app.routes';
import { coreProviders } from './core/core.providers';
import { authInterceptor } from './core/interceptors/auth.interceptor';
import { errorInterceptor } from './core/interceptors/error.interceptor';
import { loadingInterceptor } from './core/interceptors/loading.interceptor';
import { refreshInterceptor } from './core/interceptors/refresh.interceptor';

/**
 * The single composition root for the application.
 *
 * Interceptor order matters. Requests run first-to-last and responses run
 * last-to-first, so this array gives:
 *
 *   request   error -> loading -> refresh -> auth -> server
 *   response  auth  -> refresh -> loading -> error
 *
 * which is what we need: `refresh` sees the raw 401 before `error` rewrites it
 * into an ApiError, and `auth` sits innermost so a replayed request picks up the
 * newly issued token on its way back out.
 */
export const appConfig: ApplicationConfig = {
  providers: [
    provideZoneChangeDetection({ eventCoalescing: true }),
    provideRouter(
      routes,
      withComponentInputBinding(),
      // Every feature route is lazy, and Angular Material ships each component's
      // styles inside the chunk that imports it. Navigating to a not-yet-loaded
      // route therefore rendered the markup a frame before its CSS arrived —
      // visible as unstyled form fields. Preloading in the background after
      // bootstrap closes that window: by the time anything is clicked, the chunk
      // and its styles are already parsed.
      withPreloading(PreloadAllModules),
      // Land at the top of a new screen rather than wherever the previous one
      // was scrolled to, and restore position on back.
      withInMemoryScrolling({
        scrollPositionRestoration: 'enabled',
        anchorScrolling: 'enabled'
      })
    ),
    provideHttpClient(
      withInterceptors([
        errorInterceptor,
        loadingInterceptor,
        refreshInterceptor,
        authInterceptor
      ])
    ),
    // Async rather than provideAnimations(): the animation engine is fetched
    // after bootstrap instead of riding in the initial bundle. Material needs it
    // only once something animates, and nothing animates during the first paint.
    provideAnimationsAsync(),

    ...coreProviders
  ]
};
