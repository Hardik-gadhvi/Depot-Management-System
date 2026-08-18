import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { DecimalPipe, Location } from '@angular/common';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';

import { ApiError } from '../../../core/models/api-error';
import { PurchaseOrderDetail } from '../../../core/models/procurement';
import { NotificationService } from '../../../core/services/notification.service';
import {
  GoodsReceiptService,
  PurchaseOrderService
} from '../../../core/services/procurement.service';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';

@Component({
  selector: 'app-goods-receipt-create',
  standalone: true,
  imports: [
    DecimalPipe,
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    EmptyStateComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './goods-receipt-create.component.html',
  styleUrl: './goods-receipt-create.component.scss'
})
export class GoodsReceiptCreateComponent {
  private readonly formBuilder = inject(FormBuilder);
  private readonly orders = inject(PurchaseOrderService);
  private readonly receipts = inject(GoodsReceiptService);
  private readonly notifications = inject(NotificationService);
  private readonly router = inject(Router);
  private readonly location = inject(Location);

  /** Purchase order id, bound from the route. */
  readonly id = input.required<string>();

  readonly order = signal<PurchaseOrderDetail | null>(null);
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);

  readonly form = this.formBuilder.group({
    lines: this.formBuilder.array([])
  });

  /**
   * Generated once when the form is created, not per submit.
   *
   * That is the whole point: if the response is lost to a timeout and the user
   * presses the button again, the same key reaches the server, which returns the
   * original receipt rather than posting the stock a second time.
   */
  private readonly idempotencyKey = crypto.randomUUID();

  get lines(): FormArray {
    return this.form.get('lines') as FormArray;
  }

  /** Lines with something still to receive — the only ones worth showing. */
  readonly outstandingLines = computed(
    () => this.order()?.items.filter(line => line.outstandingQuantity > 0) ?? []
  );

  constructor() {
    queueMicrotask(() => this.load());
  }

  goBack(): void {
    this.location.back();
  }

  receiveAll(): void {
    // Receiving exactly what is outstanding is the common case; typing it per
    // line is friction, so it gets one button.
    this.outstandingLines().forEach((line, index) => {
      this.lines.at(index).patchValue({ quantity: line.outstandingQuantity });
    });
  }

  clearAll(): void {
    this.lines.controls.forEach(control => control.patchValue({ quantity: null }));
  }

  /** Total being received now, for the footer. */
  totalEntered(): number {
    return this.lines.controls.reduce((sum, control) => {
      const value = Number(control.value.quantity);
      return sum + (Number.isFinite(value) ? value : 0);
    }, 0);
  }

  /** Nothing entered means nothing to post — the server would reject it anyway. */
  hasAnything(): boolean {
    return this.totalEntered() > 0;
  }

  save(): void {
    if (this.form.invalid || this.saving() || !this.hasAnything()) {
      this.form.markAllAsTouched();
      return;
    }

    const current = this.order();
    if (!current) {
      return;
    }

    this.saving.set(true);

    // Blank and zero lines are dropped rather than sent as zero: a zero-quantity
    // movement is meaningless and the server rejects it.
    const items = this.lines.controls
      .map((control, index) => ({
        partId: this.outstandingLines()[index]!.partId,
        receivedQuantity: Number(control.value.quantity)
      }))
      .filter(item => Number.isFinite(item.receivedQuantity) && item.receivedQuantity > 0);

    this.receipts
      .create({
        purchaseOrderId: current.id,
        depotId: current.depotId,
        idempotencyKey: this.idempotencyKey,
        items
      })
      .subscribe({
        next: result => {
          this.notifications.success('Goods received and posted to stock.');
          this.router.navigate(['/procurement/grn', result.grnId]);
        },
        error: (err: ApiError) => {
          this.notifications.error(err);
          this.saving.set(false);
        }
      });
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.orders.getById(this.id()).subscribe({
      next: detail => {
        this.order.set(detail);

        // One control per outstanding line, each capped at what is still owed so
        // the form cannot express an over-receipt the server would refuse.
        this.lines.clear();

        for (const line of detail.items.filter(l => l.outstandingQuantity > 0)) {
          this.lines.push(
            this.formBuilder.group({
              quantity: [
                null as number | null,
                [Validators.min(0), Validators.max(line.outstandingQuantity)]
              ]
            })
          );
        }

        this.loading.set(false);
      },
      error: (err: ApiError) => {
        this.error.set(err.message);
        this.loading.set(false);
      }
    });
  }
}
