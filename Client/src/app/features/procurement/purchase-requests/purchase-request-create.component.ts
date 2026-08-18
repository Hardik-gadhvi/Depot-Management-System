import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { forkJoin } from 'rxjs';

import { ApiError } from '../../../core/models/api-error';
import { Depot, Part } from '../../../core/models/domain';
import { InventoryService } from '../../../core/services/inventory.service';
import { NotificationService } from '../../../core/services/notification.service';
import { PurchaseRequestService } from '../../../core/services/purchase-request.service';

@Component({
  selector: 'app-purchase-request-create',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './purchase-request-create.component.html',
  styleUrl: './purchase-request-create.component.scss'
})
export class PurchaseRequestCreateComponent {
  private readonly formBuilder = inject(FormBuilder);
  private readonly service = inject(PurchaseRequestService);
  private readonly inventory = inject(InventoryService);
  private readonly notifications = inject(NotificationService);
  private readonly router = inject(Router);

  readonly depots = signal<Depot[]>([]);
  readonly parts = signal<Part[]>([]);
  readonly loading = signal(true);
  readonly saving = signal(false);

  readonly form = this.formBuilder.nonNullable.group({
    depotId: ['', Validators.required],
    submitImmediately: [false],
    items: this.formBuilder.array([this.createLine()])
  });

  get items(): FormArray {
    return this.form.get('items') as FormArray;
  }

  constructor() {
    // Both lists are needed before the form is usable, so they load together
    // rather than the page rendering half-populated.
    forkJoin({
      depots: this.inventory.getDepots(),
      parts: this.inventory.searchParts({ pageSize: 100 })
    }).subscribe({
      next: ({ depots, parts }) => {
        this.depots.set(depots);
        this.parts.set(parts.items);

        if (depots.length === 1) {
          this.form.controls.depotId.setValue(depots[0]!.id);
        }

        this.loading.set(false);
      },
      error: (err: ApiError) => {
        this.notifications.error(err);
        this.loading.set(false);
      }
    });
  }

  addLine(): void {
    this.items.push(this.createLine());
  }

  removeLine(index: number): void {
    // Never leave the form with zero lines — the server rejects an empty request,
    // so the UI should not allow reaching that state.
    if (this.items.length > 1) {
      this.items.removeAt(index);
    }
  }

  /** Parts already chosen on another line, so the select can grey them out. */
  isPartTaken(partId: string, currentIndex: number): boolean {
    return this.items.controls.some(
      (control, index) => index !== currentIndex && control.value.partId === partId
    );
  }

  save(): void {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    const value = this.form.getRawValue();

    this.service
      .create({
        depotId: value.depotId,
        submitImmediately: value.submitImmediately,
        items: value.items.map((item: { partId: string; quantity: number }) => ({
          partId: item.partId,
          quantity: Number(item.quantity)
        }))
      })
      .subscribe({
        next: result => {
          this.notifications.success(
            value.submitImmediately
              ? 'Request created and submitted for approval.'
              : 'Draft request created.'
          );
          this.router.navigate(['/procurement/requests', result.purchaseRequestId]);
        },
        error: (err: ApiError) => {
          this.notifications.error(err);
          this.saving.set(false);
        }
      });
  }

  private createLine() {
    return this.formBuilder.nonNullable.group({
      partId: ['', Validators.required],
      quantity: [1, [Validators.required, Validators.min(0.01)]]
    });
  }
}
