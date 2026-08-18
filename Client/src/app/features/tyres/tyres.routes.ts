import { Routes } from '@angular/router';

/**
 * Tyres.
 *
 * Reading is open to any signed-in user and scoped to their depots by the API.
 * Fitting and removing are gated on the server; the screens hide the controls
 * rather than duplicating the rule in a route guard, because a depot manager and
 * an admin both need the same pages.
 */
export const tyreRoutes: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('./tyre-list.component').then(m => m.TyreListComponent)
  },
  {
    // Declared before ':id' so "installations" is never read as an id.
    path: 'installations',
    loadComponent: () =>
      import('./installation-list.component').then(m => m.InstallationListComponent)
  },
  {
    path: ':id',
    loadComponent: () =>
      import('./tyre-detail.component').then(m => m.TyreDetailComponent)
  }
];
