import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';

import { ApiError } from '../../../core/models/api-error';
import { Depot, StockBalance } from '../../../core/models/domain';
import { InventoryService } from '../../../core/services/inventory.service';
import { NotificationService } from '../../../core/services/notification.service';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';

@Component({
  selector: 'app-stock-issue',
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
    MatSelectModule,
    EmptyStateComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './stock-issue.component.html',
  styleUrl: './stock-issue.component.scss'
})
export class StockIssueComponent {
  private readonly formBuilder = inject(FormBuilder);
  private readonly inventory = inject(InventoryService);
  private readonly notifications = inject(NotificationService);
  private readonly router = inject(Router);

  readonly depots = signal<Depot[]>([]);
  readonly balances = signal<StockBalance[]>([]);
  readonly loadingDepots = signal(true);
  readonly loadingStock = signal(false);
  readonly saving = signal(false);

  // depotId and reason are declared non-nullable so getRawValue() yields plain
  // strings; the array has to come from the nullable builder, which is why the
  // controls are built individually rather than with nonNullable.group().
  readonly form = this.formBuilder.group({
    depotId: this.formBuilder.nonNullable.control('', Validators.required),
    reason: this.formBuilder.nonNullable.control('', [
      Validators.required,
      Validators.maxLength(250)
    ]),
    lines: this.formBuilder.array([])
  });

  /** Only parts the depot actually holds can be issued. */
  readonly issuable = computed(() =>
    this.balances().filter(balance => balance.availableQuantity > 0)
  );

  get lines(): FormArray {
    return this.form.get('lines') as FormArray;
  }

  constructor() {
    this.inventory.getDepots().subscribe({
      next: depots => {
        this.depots.set(depots);

        if (depots.length === 1) {
          this.form.controls.depotId.setValue(depots[0]!.id);
          this.onDepotChange(depots[0]!.id);
        }

        this.loadingDepots.set(false);
      },
      error: (err: ApiError) => {
        this.notifications.error(err);
        this.loadingDepots.set(false);
      }
    });
  }

  /**
   * Balances are reloaded whenever the depot changes, and the lines are reset
   * with them — a quantity entered against one depot's stock is meaningless
   * against another's.
   */
  onDepotChange(depotId: string): void {
    this.lines.clear();
    this.balances.set([]);
    this.loadingStock.set(true);

    this.inventory.searchStock({ depotId, pageSize: 100, status: 1 }).subscribe({
      next: result => {
        this.balances.set(result.items);

        for (const balance of result.items.filter(b => b.availableQuantity > 0)) {
          this.lines.push(
            this.formBuilder.group({
              quantity: [
                null as number | null,
                [Validators.min(0), Validators.max(balance.availableQuantity)]
              ]
            })
          );
        }

        this.loadingStock.set(false);
      },
      error: (err: ApiError) => {
        this.notifications.error(err);
        this.loadingStock.set(false);
      }
    });
  }

  /** What the balance will be if this issue is posted as entered. */
  remainingAfter(index: number): number {
    const available = this.issuable()[index]?.availableQuantity ?? 0;
    return available - this.entered(index);
  }

  entered(index: number): number {
    const value = Number(this.lines.at(index)?.value.quantity);
    return Number.isFinite(value) ? value : 0;
  }

  totalLines(): number {
    return this.lines.controls.filter((_, i) => this.entered(i) > 0).length;
  }

  hasAnything(): boolean {
    return this.totalLines() > 0;
  }

  clearAll(): void {
    this.lines.controls.forEach(control => control.patchValue({ quantity: null }));
  }

  save(): void {
    if (this.form.invalid || this.saving() || !this.hasAnything()) {
      this.form.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    const value = this.form.getRawValue();

    // Blank and zero lines are dropped — a zero-quantity movement is meaningless
    // and the server rejects it.
    const items = this.issuable()
      .map((balance, index) => ({ partId: balance.partId, quantity: this.entered(index) }))
      .filter(item => item.quantity > 0);

    this.inventory
      .issueStock({ depotId: value.depotId, reason: value.reason, items })
      .subscribe({
        next: () => {
          this.notifications.success(
            `Stock issued — ${items.length} ${items.length === 1 ? 'line' : 'lines'} posted to the ledger.`
          );
          // Straight to the ledger, filtered to this depot: the movements just
          // created are the confirmation.
          this.router.navigate(['/inventory/ledger'], {
            queryParams: { depotId: value.depotId }
          });
        },
        error: (err: ApiError) => {
          this.notifications.error(err);
          this.saving.set(false);
        }
      });
  }
}
