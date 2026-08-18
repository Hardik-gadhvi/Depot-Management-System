import { Routes } from '@angular/router';

import { roleGuard } from '../../core/guards/auth.guard';
import { UserRole } from '../../core/models/user-role';

/**
 * Administration.
 *
 * The parent route in `app.routes.ts` keeps out anyone below a division manager;
 * each screen here states the role it actually needs, matching the role the
 * server enforces on the endpoints behind it. User administration is Admin-only;
 * the organisation screens are shared with division managers, who create depots.
 *
 * Routing convenience, not a security control — the API authorises every request
 * independently.
 */
export const adminRoutes: Routes = [
  {
    path: 'users',
    canActivate: [roleGuard(UserRole.Admin)],
    loadComponent: () =>
      import('./users/user-list.component').then(m => m.UserListComponent)
  },
  {
    // Declared before ':id' so "new" is never read as an id.
    path: 'users/new',
    canActivate: [roleGuard(UserRole.Admin)],
    loadComponent: () =>
      import('./users/user-create.component').then(m => m.UserCreateComponent)
  },
  {
    path: 'users/:id',
    canActivate: [roleGuard(UserRole.Admin)],
    loadComponent: () =>
      import('./users/user-detail.component').then(m => m.UserDetailComponent)
  },
  {
    path: 'roles',
    canActivate: [roleGuard(UserRole.Admin)],
    loadComponent: () =>
      import('./roles/role-list.component').then(m => m.RoleListComponent)
  },
  {
    path: 'divisions',
    loadComponent: () =>
      import('./organization/division-list.component').then(m => m.DivisionListComponent)
  },
  {
    path: 'depots',
    loadComponent: () =>
      import('./organization/depot-list.component').then(m => m.DepotListComponent)
  },
  {
    path: '',
    redirectTo: 'divisions',
    pathMatch: 'full'
  }
];
