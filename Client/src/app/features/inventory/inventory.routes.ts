import { Routes } from '@angular/router';

import { roleGuard } from '../../core/guards/auth.guard';
import { UserRole } from '../../core/models/user-role';

export const inventoryRoutes: Routes = [
  {
    path: 'stock',
    loadComponent: () =>
      import('./stock/stock-overview.component').then(m => m.StockOverviewComponent)
  },
  {
    path: 'ledger',
    loadComponent: () =>
      import('./ledger/stock-ledger.component').then(m => m.StockLedgerComponent)
  },
  {
    path: 'issue',
    // Issuing moves stock, so it is depot-side work.
    canActivate: [roleGuard(UserRole.Admin, UserRole.DepotManager)],
    loadComponent: () =>
      import('./issue/stock-issue.component').then(m => m.StockIssueComponent)
  },
  {
    path: 'categories',
    loadComponent: () =>
      import('./categories/category-list.component').then(m => m.CategoryListComponent)
  },
  {
    path: 'parts',
    loadComponent: () =>
      import('./parts/part-list.component').then(m => m.PartListComponent)
  },
  {
    path: '',
    redirectTo: 'stock',
    pathMatch: 'full'
  }
];
