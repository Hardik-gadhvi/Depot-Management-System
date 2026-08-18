import { Routes } from '@angular/router';

import { authGuard, guestGuard, roleGuard } from './core/guards/auth.guard';
import { UserRole } from './core/models/user-role';

export const routes: Routes = [
  {
    path: 'auth',
    canActivate: [guestGuard],
    loadChildren: () =>
      import('./features/auth/auth.routes').then(r => r.authRoutes)
  },
  {
    // Everything inside the shell shares one guard and one layout instance,
    // so the sidebar and header are not torn down on navigation.
    path: '',
    canActivate: [authGuard],
    loadComponent: () =>
      import('./layouts/main-layout/main-layout.component')
        .then(m => m.MainLayoutComponent),
    children: [
      {
        path: 'dashboard',
        loadChildren: () =>
          import('./features/dashboard/dashboard.routes').then(r => r.dashboardRoutes)
      },
      {
        path: 'procurement',
        loadChildren: () =>
          import('./features/procurement/procurement.routes').then(r => r.procurementRoutes)
      },
      {
        path: 'inventory',
        loadChildren: () =>
          import('./features/inventory/inventory.routes').then(r => r.inventoryRoutes)
      },
      {
        path: 'reports',
        loadChildren: () =>
          import('./features/reports/reports.routes').then(r => r.reportsRoutes)
      },
      {
        path: 'profile',
        loadComponent: () =>
          import('./features/profile/profile.component').then(m => m.ProfileComponent)
      },
      {
        path: 'tyres',
        loadChildren: () =>
          import('./features/tyres/tyres.routes').then(r => r.tyreRoutes)
      },
      {
        path: 'admin',
        // The coarse gate: nobody below a division manager has business in here
        // at all. Individual screens narrow it further — user administration is
        // Admin-only — but this stops a new route being left open by omission.
        canActivate: [roleGuard(UserRole.Admin, UserRole.DivisionManager)],
        loadChildren: () =>
          import('./features/admin/admin.routes').then(r => r.adminRoutes)
      },
      {
        path: '',
        redirectTo: 'dashboard',
        pathMatch: 'full'
      }
    ]
  },
  {
    path: '**',
    redirectTo: ''
  }
];
