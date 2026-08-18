import { Routes } from '@angular/router';

import { roleGuard } from '../../core/guards/auth.guard';
import { UserRole } from '../../core/models/user-role';

export const procurementRoutes: Routes = [
  // --- Purchase requests ----------------------------------------------------
  {
    path: 'requests/new',
    // Ahead of the :id route on purpose — otherwise "new" is parsed as an id.
    canActivate: [roleGuard(UserRole.Admin, UserRole.DepotManager)],
    loadComponent: () =>
      import('./purchase-requests/purchase-request-create.component')
        .then(m => m.PurchaseRequestCreateComponent)
  },
  {
    path: 'requests/:id',
    loadComponent: () =>
      import('./purchase-requests/purchase-request-detail.component')
        .then(m => m.PurchaseRequestDetailComponent)
  },
  {
    path: 'requests',
    loadComponent: () =>
      import('./purchase-requests/purchase-request-list.component')
        .then(m => m.PurchaseRequestListComponent)
  },

  // --- Purchase orders ------------------------------------------------------
  {
    path: 'orders/new',
    // Raising an order is the division-side counterpart of approving.
    canActivate: [roleGuard(UserRole.Admin, UserRole.DivisionManager)],
    loadComponent: () =>
      import('./purchase-orders/purchase-order-create.component')
        .then(m => m.PurchaseOrderCreateComponent)
  },
  {
    path: 'orders/:id/receive',
    canActivate: [roleGuard(UserRole.Admin, UserRole.DepotManager)],
    loadComponent: () =>
      import('./goods-receipts/goods-receipt-create.component')
        .then(m => m.GoodsReceiptCreateComponent)
  },
  {
    path: 'orders/:id',
    loadComponent: () =>
      import('./purchase-orders/purchase-order-detail.component')
        .then(m => m.PurchaseOrderDetailComponent)
  },
  {
    path: 'orders',
    loadComponent: () =>
      import('./purchase-orders/purchase-order-list.component')
        .then(m => m.PurchaseOrderListComponent)
  },

  // --- Goods receipts -------------------------------------------------------
  {
    path: 'grn/:id',
    loadComponent: () =>
      import('./goods-receipts/goods-receipt-detail.component')
        .then(m => m.GoodsReceiptDetailComponent)
  },
  {
    path: 'grn',
    loadComponent: () =>
      import('./goods-receipts/goods-receipt-list.component')
        .then(m => m.GoodsReceiptListComponent)
  },

  {
    path: '',
    redirectTo: 'requests',
    pathMatch: 'full'
  }
];
