import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatSelectModule } from '@angular/material/select';
import { MatTooltipModule } from '@angular/material/tooltip';
import { debounceTime, distinctUntilChanged } from 'rxjs';

import { exportFileName, saveBlob } from '../../../core/http/download';
import { ApiError } from '../../../core/models/api-error';
import {
  Depot,
  StockBalance,
  StockQuery,
  StockStatusFilter,
  stockShortfall
} from '../../../core/models/domain';
import { DEFAULT_PAGE_SIZE, PagedResponse, emptyPage } from '../../../core/models/paged-response';
import { InventoryService } from '../../../core/services/inventory.service';
import { NotificationService } from '../../../core/services/notification.service';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { TableSkeletonComponent } from '../../../shared/components/table-skeleton/table-skeleton.component';

/**
 * What needs reordering.
 *
 * The same query the stock overview runs, with one filter pinned and a different
 * question in mind — so it reuses `/api/stock` rather than growing a second
 * endpoint that would have to be kept in step. What makes it a report rather than
 * a list is the sort (most urgent first), the shortfall column, and the export.
 */
@Component({
  selector: 'app-low-stock',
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
    EmptyStateComponent,
    TableSkeletonComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './low-stock.component.html',
  styleUrl: './low-stock.component.scss'
})
export class LowStockComponent implements OnInit {
  private readonly inventory = inject(InventoryService);
  private readonly notifications = inject(NotificationService);
  // Passed explicitly because ngOnInit is not an injection context — the bare
  // takeUntilDestroyed() overload asserts that it is.
  private readonly destroyRef = inject(DestroyRef);

  readonly page = signal<PagedResponse<StockBalance>>(emptyPage());
  readonly depots = signal<Depot[]>([]);
  readonly loading = signal(true);
  readonly exporting = signal(false);
  readonly error = signal<string | null>(null);

  readonly search = new FormControl('', { nonNullable: true });
  readonly pageSizeOptions = [10, 20, 50, 100];

  readonly shortfall = stockShortfall;

  depotId: string = '';

  /**
   * The status is fixed — it is what makes this the low-stock report — and the
   * default sort is the biggest shortfall first, because a buyer works down the
   * list rather than looking anything up in it.
   */
  private query: StockQuery = {
    pageNumber: 1,
    pageSize: DEFAULT_PAGE_SIZE,
    status: StockStatusFilter.BelowReorder,
    sortBy: 'shortfall',
    sortDescending: true
  };

  ngOnInit(): void {
    this.inventory.getDepots().subscribe({
      next: depots => this.depots.set(depots),
      // A missing depot list costs the filter, not the report.
      error: () => this.depots.set([])
    });

    this.search.valueChanges
      .pipe(debounceTime(350), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef))
      .subscribe(value => {
        this.query = { ...this.query, search: value || undefined, pageNumber: 1 };
        this.load();
      });

    this.load();
  }

  onDepotChange(depotId: string): void {
    this.depotId = depotId;
    this.query = { ...this.query, depotId: depotId || undefined, pageNumber: 1 };
    this.load();
  }

  onPage(event: PageEvent): void {
    this.query = { ...this.query, pageNumber: event.pageIndex + 1, pageSize: event.pageSize };
    this.load();
  }

  sortBy(column: string): void {
    // Shortfall starts descending — largest first is the useful direction for it,
    // where a code or a name reads better ascending.
    const startDescending = column === 'shortfall';

    const sortDescending =
      this.query.sortBy === column ? !this.query.sortDescending : startDescending;

    this.query = { ...this.query, sortBy: column, sortDescending, pageNumber: 1 };
    this.load();
  }

  sortIcon(column: string): string {
    if (this.query.sortBy !== column) return 'unfold_more';
    return this.query.sortDescending ? 'arrow_downward' : 'arrow_upward';
  }

  isSorted(column: string): boolean {
    return this.query.sortBy === column;
  }

  hasFilters(): boolean {
    return Boolean(this.query.search || this.query.depotId);
  }

  /**
   * Exports every row the filter matches, not the page on screen.
   *
   * The server refuses rather than truncates when that would be too large, and
   * the refusal carries the row count — which is why the error is surfaced
   * verbatim instead of being replaced with "export failed".
   */
  exportCsv(): void {
    if (this.exporting()) {
      return;
    }

    this.exporting.set(true);

    this.inventory.exportStock(this.query).subscribe({
      next: blob => {
        saveBlob(blob, exportFileName('low-stock'));
        this.exporting.set(false);
      },
      error: (err: ApiError) => {
        this.notifications.error(err);
        this.exporting.set(false);
      }
    });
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
