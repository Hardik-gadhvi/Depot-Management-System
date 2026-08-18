import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { DatePipe, DecimalPipe, Location } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';

import { AuthStateService } from '../../../core/auth/auth-state.service';
import { ApiError } from '../../../core/models/api-error';
import { UserRole } from '../../../core/models/user-role';
import { PurchaseOrderDetail } from '../../../core/models/procurement';
import { PurchaseOrderService } from '../../../core/services/procurement.service';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { StatusBadgeComponent } from '../../../shared/components/status-badge/status-badge.component';

@Component({
  selector: 'app-purchase-order-detail',
  standalone: true,
  imports: [
    DatePipe,
    DecimalPipe,
    RouterLink,
    MatButtonModule,
    MatIconModule,
    MatProgressSpinnerModule,
    EmptyStateComponent,
    StatusBadgeComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './purchase-order-detail.component.html',
  styleUrl: './purchase-order-detail.component.scss'
})
export class PurchaseOrderDetailComponent {
  private readonly service = inject(PurchaseOrderService);
  private readonly authState = inject(AuthStateService);
  private readonly location = inject(Location);

  readonly id = input.required<string>();

  readonly order = signal<PurchaseOrderDetail | null>(null);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  /**
   * Receiving is offered only when there is something outstanding and the user
   * is on the depot side. The API enforces both independently; this just avoids
   * showing a button that would always fail.
   */
  readonly canReceive = computed(() => {
    const order = this.order();

    return (
      order !== null &&
      !order.isFullyReceived &&
      this.authState.hasAnyRole([UserRole.Admin, UserRole.DepotManager])
    );
  });

  readonly totalOrdered = computed(() =>
    this.order()?.items.reduce((sum, line) => sum + line.quantity, 0) ?? 0
  );

  readonly totalReceived = computed(() =>
    this.order()?.items.reduce((sum, line) => sum + line.receivedQuantity, 0) ?? 0
  );

  /** 0–100. Drives the fulfilment bar in the header. */
  readonly receivedPercent = computed(() => {
    const ordered = this.totalOrdered();
    return ordered === 0 ? 0 : Math.round((this.totalReceived() / ordered) * 100);
  });

  constructor() {
    queueMicrotask(() => this.load());
  }

  goBack(): void {
    this.location.back();
  }

  /** Per-line receipt state, so a partly received line reads differently to a complete one. */
  lineTone(outstanding: number, received: number): 'neutral' | 'success' | 'warning' {
    if (outstanding === 0) return 'success';
    return received > 0 ? 'warning' : 'neutral';
  }

  lineLabel(outstanding: number, received: number): string {
    if (outstanding === 0) return 'Complete';
    return received > 0 ? 'Part received' : 'Awaiting';
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.service.getById(this.id()).subscribe({
      next: detail => {
        this.order.set(detail);
        this.loading.set(false);
      },
      error: (err: ApiError) => {
        this.error.set(err.message);
        this.loading.set(false);
      }
    });
  }
}
