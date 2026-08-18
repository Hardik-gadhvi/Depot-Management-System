import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatSelectModule } from '@angular/material/select';
import { MatTooltipModule } from '@angular/material/tooltip';
import { debounceTime, distinctUntilChanged } from 'rxjs';

import { ApiError } from '../../../core/models/api-error';
import {
  Depot,
  StockLedgerQuery,
  StockMovement,
  TransactionType
} from '../../../core/models/domain';
import { DEFAULT_PAGE_SIZE, PagedResponse, emptyPage } from '../../../core/models/paged-response';
import { InventoryService } from '../../../core/services/inventory.service';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { StatusBadgeComponent } from '../../../shared/components/status-badge/status-badge.component';
import { TableSkeletonComponent } from '../../../shared/components/table-skeleton/table-skeleton.component';

@Component({
  selector: 'app-stock-ledger',
  standalone: true,
  imports: [
    DatePipe,
    DecimalPipe,
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatPaginatorModule,
    MatSelectModule,
    MatTooltipModule,
    EmptyStateComponent,
    StatusBadgeComponent,
    TableSkeletonComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './stock-ledger.component.html',
  styleUrl: './stock-ledger.component.scss'
})
export class StockLedgerComponent implements OnInit {
  private readonly inventory = inject(InventoryService);
  // Passed explicitly because ngOnInit is not an injection context. The
  // argument-less overload asserts that it is and throws NG0203 at runtime —
  // not at build time, which is why this went unnoticed until a screen was
  // opened.
  private readonly destroyRef = inject(DestroyRef);
  private readonly route = inject(ActivatedRoute);

  readonly page = signal<PagedResponse<StockMovement>>(emptyPage());
  readonly depots = signal<Depot[]>([]);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  readonly search = new FormControl('', { nonNullable: true });
  readonly depotId = new FormControl<string | null>(null);
  readonly movementType = new FormControl<TransactionType | null>(null);

  readonly types = [
    { value: TransactionType.GRN, label: 'Receipts' },
    { value: TransactionType.ISSUE, label: 'Issues' },
    { value: TransactionType.ADJUSTMENT, label: 'Adjustments' }
  ];

  readonly pageSizeOptions = [20, 50, 100];

  private query: StockLedgerQuery = { pageNumber: 1, pageSize: DEFAULT_PAGE_SIZE };

  ngOnInit(): void {
    this.inventory.getDepots().subscribe({
      next: depots => this.depots.set(depots),
      error: () => this.depots.set([])
    });

    // Deep-linkable: the stock overview links here filtered to one part, so a
    // balance can be traced to the movements that produced it in one click.
    const params = this.route.snapshot.queryParamMap;

    this.query = {
      pageNumber: 1,
      pageSize: DEFAULT_PAGE_SIZE,
      partId: params.get('partId') ?? undefined,
      depotId: params.get('depotId') ?? undefined
    };

    if (this.query.depotId) {
      this.depotId.setValue(this.query.depotId, { emitEvent: false });
    }

    this.search.valueChanges
      .pipe(debounceTime(350), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef))
      .subscribe(value => this.applyFilter({ search: value || undefined }));

    this.load();
  }

  onDepotChange(value: string | null): void {
    this.applyFilter({ depotId: value ?? undefined });
  }

  onTypeChange(value: TransactionType | null): void {
    this.applyFilter({ transactionType: value ?? undefined });
  }

  onPage(event: PageEvent): void {
    this.query = { ...this.query, pageNumber: event.pageIndex + 1, pageSize: event.pageSize };
    this.load();
  }

  hasFilters(): boolean {
    return Boolean(
      this.query.search || this.query.depotId || this.query.transactionType || this.query.partId
    );
  }

  /** True when the view is pinned to a single part, which changes the empty copy. */
  isPartScoped(): boolean {
    return Boolean(this.query.partId);
  }

  clearFilters(): void {
    this.search.setValue('', { emitEvent: false });
    this.depotId.setValue(null, { emitEvent: false });
    this.movementType.setValue(null, { emitEvent: false });
    this.query = { pageNumber: 1, pageSize: this.query.pageSize };
    this.load();
  }

  /**
   * Direction is encoded in more than the sign: receipts read green and issues
   * red, so an outward movement is recognisable without reading the number.
   */
  toneFor(movement: StockMovement): 'success' | 'error' | 'neutral' {
    if (movement.quantityChanged > 0) return 'success';
    if (movement.quantityChanged < 0) return 'error';
    return 'neutral';
  }

  typeTone(type: string): 'success' | 'warning' | 'info' | 'neutral' {
    switch (type) {
      case 'GRN': return 'success';
      case 'ISSUE': return 'warning';
      case 'ADJUSTMENT': return 'info';
      default: return 'neutral';
    }
  }

  /** Explicit sign, so +3 and −3 are distinguishable at a glance. */
  signed(value: number): string {
    return value > 0 ? '+' : '';
  }

  private applyFilter(patch: Partial<StockLedgerQuery>): void {
    this.query = { ...this.query, ...patch, pageNumber: 1 };
    this.load();
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.inventory.searchMovements(this.query).subscribe({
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
