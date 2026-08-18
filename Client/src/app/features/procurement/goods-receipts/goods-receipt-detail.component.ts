import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { DatePipe, DecimalPipe, Location } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';

import { ApiError } from '../../../core/models/api-error';
import { GoodsReceiptDetail } from '../../../core/models/procurement';
import { GoodsReceiptService } from '../../../core/services/procurement.service';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';

@Component({
  selector: 'app-goods-receipt-detail',
  standalone: true,
  imports: [
    DatePipe,
    DecimalPipe,
    RouterLink,
    MatButtonModule,
    MatIconModule,
    MatProgressSpinnerModule,
    EmptyStateComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './goods-receipt-detail.component.html',
  styleUrl: './goods-receipt-detail.component.scss'
})
export class GoodsReceiptDetailComponent {
  private readonly service = inject(GoodsReceiptService);
  private readonly location = inject(Location);

  readonly id = input.required<string>();

  readonly receipt = signal<GoodsReceiptDetail | null>(null);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  readonly totalQuantity = computed(() =>
    this.receipt()?.items.reduce((sum, line) => sum + line.receivedQuantity, 0) ?? 0
  );

  constructor() {
    queueMicrotask(() => this.load());
  }

  goBack(): void {
    this.location.back();
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.service.getById(this.id()).subscribe({
      next: detail => {
        this.receipt.set(detail);
        this.loading.set(false);
      },
      error: (err: ApiError) => {
        this.error.set(err.message);
        this.loading.set(false);
      }
    });
  }
}
