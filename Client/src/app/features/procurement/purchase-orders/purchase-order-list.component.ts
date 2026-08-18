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
import { debounceTime, distinctUntilChanged } from 'rxjs';

import { ApiError } from '../../../core/models/api-error';
import { PurchaseOrderQuery, PurchaseOrderSummary } from '../../../core/models/domain';
import { DEFAULT_PAGE_SIZE, PagedResponse, emptyPage } from '../../../core/models/paged-response';
import { PurchaseOrderService } from '../../../core/services/procurement.service';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { TableSkeletonComponent } from '../../../shared/components/table-skeleton/table-skeleton.component';

@Component({
  selector: 'app-purchase-order-list',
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
    EmptyStateComponent,
    TableSkeletonComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './purchase-order-list.component.html',
  styleUrl: '../procurement-table.scss'
})
export class PurchaseOrderListComponent implements OnInit {
  private readonly service = inject(PurchaseOrderService);
  // Passed explicitly because ngOnInit is not an injection context. The
  // argument-less overload asserts that it is and throws NG0203 at runtime —
  // not at build time, which is why this went unnoticed until a screen was
  // opened.
  private readonly destroyRef = inject(DestroyRef);
  private readonly router = inject(Router);

  readonly page = signal<PagedResponse<PurchaseOrderSummary>>(emptyPage());
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  readonly search = new FormControl('', { nonNullable: true });
  readonly pageSizeOptions = [10, 20, 50, 100];

  private query: PurchaseOrderQuery = { pageNumber: 1, pageSize: DEFAULT_PAGE_SIZE };

  ngOnInit(): void {
    this.search.valueChanges
      .pipe(debounceTime(350), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef))
      .subscribe(value => {
        this.query = { ...this.query, search: value || undefined, pageNumber: 1 };
        this.load();
      });

    this.load();
  }

  onPage(event: PageEvent): void {
    this.query = { ...this.query, pageNumber: event.pageIndex + 1, pageSize: event.pageSize };
    this.load();
  }

  open(order: PurchaseOrderSummary): void {
    this.router.navigate(['/procurement/orders', order.id]);
  }

  hasFilters(): boolean {
    return Boolean(this.query.search);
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
