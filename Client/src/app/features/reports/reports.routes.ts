import { Routes } from '@angular/router';

/**
 * Reports.
 *
 * Open to every signed-in user, matching the endpoints behind them: the stock
 * queries these read are not role-gated. What a user may *see* is a row-level
 * question the system does not yet answer — noted in HANDOFF.md.
 */
export const reportsRoutes: Routes = [
  {
    path: 'stock',
    loadComponent: () =>
      import('./stock-summary/stock-summary.component').then(m => m.StockSummaryComponent)
  },
  {
    path: 'procurement',
    loadComponent: () =>
      import('./procurement/procurement-report.component')
        .then(m => m.ProcurementReportComponent)
  },
  {
    path: 'low-stock',
    loadComponent: () =>
      import('./low-stock/low-stock.component').then(m => m.LowStockComponent)
  },
  {
    path: '',
    redirectTo: 'stock',
    pathMatch: 'full'
  }
];
