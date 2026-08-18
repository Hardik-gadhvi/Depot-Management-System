import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';

import { AuthStateService } from '../../../core/auth/auth-state.service';
import { ApiError } from '../../../core/models/api-error';
import { purchaseRequestStatusTone } from '../../../core/models/domain';
import { UserRole } from '../../../core/models/user-role';
import { DashboardSummary } from '../../../core/models/procurement';
import { InventoryService } from '../../../core/services/inventory.service';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { StatusBadgeComponent } from '../../../shared/components/status-badge/status-badge.component';

interface Tile {
  label: string;
  value: number;
  icon: string;
  hint: string;
  tone: 'neutral' | 'info' | 'warning' | 'success' | 'error';
  link?: string;
  queryParams?: Record<string, string | number>;
}

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [
    DatePipe,
    DecimalPipe,
    RouterLink,
    MatButtonModule,
    MatIconModule,
    EmptyStateComponent,
    StatusBadgeComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss'
})
export class DashboardComponent {
  private readonly inventory = inject(InventoryService);

  readonly authState = inject(AuthStateService);

  readonly summary = signal<DashboardSummary | null>(null);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  readonly tone = purchaseRequestStatusTone;
  readonly canRaiseRequest = computed(() =>
    this.authState.hasAnyRole([UserRole.Admin, UserRole.DepotManager])
  );

  readonly procurementTiles = computed<Tile[]>(() => {
    const data = this.summary()?.procurement;
    if (!data) return [];

    return [
      {
        label: 'Awaiting approval',
        value: data.awaitingApproval,
        icon: 'pending_actions',
        hint: 'Submitted, needs a decision',
        // Only tinted when there is actually something to act on — a permanent
        // amber tile stops meaning anything.
        tone: data.awaitingApproval > 0 ? 'warning' : 'neutral',
        link: '/procurement/requests',
        queryParams: { status: 2 }
      },
      {
        label: 'Ready to order',
        value: data.readyToOrder,
        icon: 'task_alt',
        hint: 'Approved, no order raised',
        tone: data.readyToOrder > 0 ? 'success' : 'neutral',
        link: '/procurement/requests',
        queryParams: { status: 3 }
      },
      {
        label: 'Purchase orders',
        value: data.purchaseOrders,
        icon: 'receipt_long',
        hint: 'Raised to date',
        tone: 'info',
        link: '/procurement/orders'
      },
      {
        label: 'Receipts this week',
        value: data.receiptsThisWeek,
        icon: 'inventory',
        hint: 'Posted to the stock ledger',
        tone: 'neutral'
      }
    ];
  });

  readonly inventoryTiles = computed<Tile[]>(() => {
    const data = this.summary()?.inventory;
    if (!data) return [];

    return [
      {
        label: 'Parts in catalogue',
        value: data.totalParts,
        icon: 'settings_input_component',
        hint: 'Active part masters',
        tone: 'neutral',
        link: '/inventory/parts'
      },
      {
        label: 'Low stock',
        value: data.lowStock,
        icon: 'trending_down',
        hint: 'At or below reorder level',
        tone: data.lowStock > 0 ? 'warning' : 'neutral',
        link: '/inventory/stock'
      },
      {
        label: 'Zero stock',
        value: data.zeroStock,
        icon: 'production_quantity_limits',
        hint: 'Stocked parts with no balance',
        tone: data.zeroStock > 0 ? 'warning' : 'neutral',
        link: '/inventory/stock',
        queryParams: { status: 2 }
      },
      {
        label: 'Negative balances',
        value: data.negativeStock,
        icon: 'report',
        // Should be structurally impossible now, so any value here is an
        // anomaly rather than a warning.
        hint: data.negativeStock > 0 ? 'Investigate — should be zero' : 'None, as expected',
        tone: data.negativeStock > 0 ? 'error' : 'neutral',
        link: '/inventory/stock',
        queryParams: { status: 3 }
      }
    ];
  });

  get greeting(): string {
    const hour = new Date().getHours();
    if (hour < 12) return 'Good morning';
    if (hour < 17) return 'Good afternoon';
    return 'Good evening';
  }

  constructor() {
    this.load();
  }

  reload(): void {
    this.load();
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.inventory.getDashboard().subscribe({
      next: data => {
        this.summary.set(data);
        this.loading.set(false);
      },
      error: (err: ApiError) => {
        this.error.set(err.message);
        this.loading.set(false);
      }
    });
  }
}
