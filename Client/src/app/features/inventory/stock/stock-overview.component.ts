import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DecimalPipe } from '@angular/common';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatSelectModule } from '@angular/material/select';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { debounceTime, distinctUntilChanged } from 'rxjs';

import { ApiError } from '../../../core/models/api-error';
import { Depot, StockBalance, StockQuery, StockStatusFilter } from '../../../core/models/domain';
import { DEFAULT_PAGE_SIZE, PagedResponse, emptyPage } from '../../../core/models/paged-response';
import { InventoryService } from '../../../core/services/inventory.service';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { StatusBadgeComponent } from '../../../shared/components/status-badge/status-badge.component';
import { TableSkeletonComponent } from '../../../shared/components/table-skeleton/table-skeleton.component';

@Component({
  selector: 'app-stock-overview',
  standalone: true,
  imports: [
    DecimalPipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatPaginatorModule,
    MatSelectModule,
    MatTooltipModule,
    RouterLink,
    EmptyStateComponent,
    StatusBadgeComponent,
    TableSkeletonComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './stock-overview.component.html',
  styleUrl: './stock-overview.component.scss'
})
export class StockOverviewComponent implements OnInit {
  private readonly inventory = inject(InventoryService);
  // Passed explicitly because ngOnInit is not an injection context. The
  // argument-less overload asserts that it is and throws NG0203 at runtime —
  // not at build time, which is why this went unnoticed until a screen was
  // opened.
  private readonly destroyRef = inject(DestroyRef);
  private readonly route = inject(ActivatedRoute);

  readonly page = signal<PagedResponse<StockBalance>>(emptyPage());
  readonly depots = signal<Depot[]>([]);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  readonly search = new FormControl('', { nonNullable: true });
  readonly depotId = new FormControl<string | null>(null);
  readonly status = new FormControl<StockStatusFilter | null>(null);

  readonly statuses = [
    { value: StockStatusFilter.InStock, label: 'In stock' },
    { value: StockStatusFilter.Zero, label: 'Zero stock' },
    { value: StockStatusFilter.Negative, label: 'Negative (anomaly)' },
    { value: StockStatusFilter.BelowReorder, label: 'Below reorder level' }
  ];

  readonly pageSizeOptions = [10, 20, 50, 100];

  private query: StockQuery = { pageNumber: 1, pageSize: DEFAULT_PAGE_SIZE };

  ngOnInit(): void {
    this.inventory.getDepots().subscribe({
      next: depots => this.depots.set(depots),
      error: () => this.depots.set([])
    });

    // Deep-linkable, like the ledger. The dashboard tiles and the stock report
    // have always linked here with ?status=…; until this was read they landed on
    // an unfiltered list, which quietly answered a different question from the
    // count that was clicked.
    const status = this.route.snapshot.queryParamMap.get('status');
    const depotId = this.route.snapshot.queryParamMap.get('depotId');

    if (status !== null || depotId !== null) {
      const parsed = status === null ? undefined : Number(status);

      this.query = {
        ...this.query,
        // A junk value in the URL filters nothing rather than filtering to NaN.
        status: parsed !== undefined && StockStatusFilter[parsed] !== undefined
          ? (parsed as StockStatusFilter)
          : undefined,
        depotId: depotId ?? undefined
      };

      if (this.query.status !== undefined) {
        this.status.setValue(this.query.status, { emitEvent: false });
      }

      if (this.query.depotId) {
        this.depotId.setValue(this.query.depotId, { emitEvent: false });
      }
    }

    this.search.valueChanges
      .pipe(debounceTime(350), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef))
      .subscribe(value => this.applyFilter({ search: value || undefined }));

    this.load();
  }

  onDepotChange(value: string | null): void {
    this.applyFilter({ depotId: value ?? undefined });
  }

  onStatusChange(value: StockStatusFilter | null): void {
    this.applyFilter({ status: value ?? undefined });
  }

  onPage(event: PageEvent): void {
    this.query = { ...this.query, pageNumber: event.pageIndex + 1, pageSize: event.pageSize };
    this.load();
  }

  hasFilters(): boolean {
    return Boolean(this.query.search || this.query.depotId || this.query.status !== undefined);
  }

  clearFilters(): void {
    this.search.setValue('', { emitEvent: false });
    this.depotId.setValue(null, { emitEvent: false });
    this.status.setValue(null, { emitEvent: false });
    this.query = { pageNumber: 1, pageSize: this.query.pageSize };
    this.load();
  }

  /**
   * A negative balance is not "low stock" — it is impossible, and means
   * something posted twice or out of order. It gets the error tone so it cannot
   * be mistaken for a routine shortage.
   */
  toneFor(quantity: number): 'error' | 'warning' | 'success' {
    if (quantity < 0) return 'error';
    if (quantity === 0) return 'warning';
    return 'success';
  }

  labelFor(quantity: number): string {
    if (quantity < 0) return 'Negative';
    if (quantity === 0) return 'Out of stock';
    return 'In stock';
  }

  private applyFilter(patch: Partial<StockQuery>): void {
    this.query = { ...this.query, ...patch, pageNumber: 1 };
    this.load();
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.inventory.searchStock(this.query).subscribe({
      next: result => {
        this.page.set(result);
        this.loading.set(false);
      },
      error: (err: ApiError) => {
        this.error.set(err.message);
        this.loading.set(false);
      }
    });
  }
}
