import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe, Location } from '@angular/common';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';

import { ApiError } from '../../../core/models/api-error';
import { PurchaseRequestStatus } from '../../../core/models/domain';
import { PurchaseRequestDetail } from '../../../core/models/procurement';
import { NotificationService } from '../../../core/services/notification.service';
import { PurchaseOrderService } from '../../../core/services/procurement.service';
import { PurchaseRequestService } from '../../../core/services/purchase-request.service';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';

@Component({
  selector: 'app-purchase-order-create',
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
  templateUrl: './purchase-order-create.component.html',
  styleUrl: './purchase-order-create.component.scss'
})
export class PurchaseOrderCreateComponent {
  private readonly formBuilder = inject(FormBuilder);
  private readonly requests = inject(PurchaseRequestService);
  private readonly orders = inject(PurchaseOrderService);
  private readonly notifications = inject(NotificationService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly location = inject(Location);

  readonly request = signal<PurchaseRequestDetail | null>(null);
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);

  readonly form = this.formBuilder.group({
    lines: this.formBuilder.array([])
  });

  /** Only an approved request can become an order — the API enforces the same. */
  readonly isApproved = computed(
    () => this.request()?.statusId === PurchaseRequestStatus.Approved
  );

  get lines(): FormArray {
    return this.form.get('lines') as FormArray;
  }

  constructor() {
    const requestId = this.route.snapshot.queryParamMap.get('requestId');

    if (!requestId) {
      this.error.set('No purchase request was specified.');
      this.loading.set(false);
      return;
    }

    this.load(requestId);
  }

  goBack(): void {
    this.location.back();
  }

  /** Running totals, recomputed from the form so they track what is typed. */
  lineTotal(index: number): number {
    const value = this.lines.at(index).value;
    return this.toNumber(value.quantity) * this.toNumber(value.unitPrice);
  }

  lineGst(index: number): number {
    const value = this.lines.at(index).value;
    return (this.lineTotal(index) * this.toNumber(value.gstPercent)) / 100;
  }

  subTotal(): number {
    return this.lines.controls.reduce((sum, _, i) => sum + this.lineTotal(i), 0);
  }

  gstTotal(): number {
    return this.lines.controls.reduce((sum, _, i) => sum + this.lineGst(i), 0);
  }

  grandTotal(): number {
    return this.subTotal() + this.gstTotal();
  }

  save(): void {
    const current = this.request();

    if (!current || this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    this.saving.set(true);

    this.orders
      .create({
        purchaseRequestId: current.id,
        items: this.lines.controls.map((control, index) => ({
          partId: current.items[index]!.partId,
          quantity: this.toNumber(control.value.quantity),
          unitPrice: this.toNumber(control.value.unitPrice),
          gstPercent: this.toNumber(control.value.gstPercent)
        }))
      })
      .subscribe({
        next: result => {
          this.notifications.success('Purchase order raised.');
          this.router.navigate(['/procurement/orders', result.purchaseOrderId]);
        },
        error: (err: ApiError) => {
          this.notifications.error(err);
          this.saving.set(false);
        }
      });
  }

  private load(requestId: string): void {
    this.requests.getById(requestId).subscribe({
      next: detail => {
        this.request.set(detail);

        // Quantities carry over from the approved request; price and GST are what
        // the buyer adds. Pre-filling the quantity avoids retyping a figure that
        // has already been approved.
        this.lines.clear();

        for (const item of detail.items) {
          this.lines.push(
            this.formBuilder.group({
              quantity: [
                item.quantity,
                [Validators.required, Validators.min(0.01)]
              ],
              unitPrice: [null as number | null, [Validators.required, Validators.min(0)]],
              gstPercent: [18, [Validators.required, Validators.min(0), Validators.max(100)]]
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

  private toNumber(value: unknown): number {
    const parsed = Number(value);
    return Number.isFinite(parsed) ? parsed : 0;
  }
}
