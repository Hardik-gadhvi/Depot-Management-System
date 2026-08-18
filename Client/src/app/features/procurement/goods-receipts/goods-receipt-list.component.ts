import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatSelectModule } from '@angular/material/select';
import { debounceTime, distinctUntilChanged } from 'rxjs';

import { ApiError } from '../../../core/models/api-error';
import { Depot, GoodsReceiptQuery } from '../../../core/models/domain';
import { DEFAULT_PAGE_SIZE, PagedResponse, emptyPage } from '../../../core/models/paged-response';
import { GoodsReceiptSummary } from '../../../core/models/procurement';
import { InventoryService } from '../../../core/services/inventory.service';
import { GoodsReceiptService } from '../../../core/services/procurement.service';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { TableSkeletonComponent } from '../../../shared/components/table-skeleton/table-skeleton.component';

@Component({
  selector: 'app-goods-receipt-list',
  standalone: true,
  imports: [
    DatePipe,
    DecimalPipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatPaginatorModule,
    MatSelectModule,
    EmptyStateComponent,
    TableSkeletonComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './goods-receipt-list.component.html',
  styleUrl: '../procurement-table.scss'
})
export class GoodsReceiptListComponent implements OnInit {
  private readonly service = inject(GoodsReceiptService);
  // Passed explicitly because ngOnInit is not an injection context. The
  // argument-less overload asserts that it is and throws NG0203 at runtime —
  // not at build time, which is why this went unnoticed until a screen was
  // opened.
  private readonly destroyRef = inject(DestroyRef);
  private readonly inventory = inject(InventoryService);
  private readonly router = inject(Router);

  readonly page = signal<PagedResponse<GoodsReceiptSummary>>(emptyPage());
  readonly depots = signal<Depot[]>([]);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  readonly search = new FormControl('', { nonNullable: true });
  readonly depotId = new FormControl<string | null>(null);
  readonly pageSizeOptions = [10, 20, 50, 100];

  private query: GoodsReceiptQuery = { pageNumber: 1, pageSize: DEFAULT_PAGE_SIZE };

  ngOnInit(): void {
    this.inventory.getDepots().subscribe({
      next: depots => this.depots.set(depots),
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

  onDepotChange(value: string | null): void {
    this.query = { ...this.query, depotId: value ?? undefined, pageNumber: 1 };
    this.load();
  }

  onPage(event: PageEvent): void {
    this.query = { ...this.query, pageNumber: event.pageIndex + 1, pageSize: event.pageSize };
    this.load();
  }

  open(receipt: GoodsReceiptSummary): void {
    this.router.navigate(['/procurement/grn', receipt.id]);
  }

  hasFilters(): boolean {
    return Boolean(this.query.search || this.query.depotId);
  }

  clearFilters(): void {
    this.search.setValue('', { emitEvent: false });
    this.depotId.setValue(null, { emitEvent: false });
    this.query = { pageNumber: 1, pageSize: this.query.pageSize };
    this.load();
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.service.search(this.query).subscribe({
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
