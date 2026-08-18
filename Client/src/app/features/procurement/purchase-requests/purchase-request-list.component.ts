import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatSelectModule } from '@angular/material/select';
import { debounceTime, distinctUntilChanged, startWith } from 'rxjs';

import { ApiError } from '../../../core/models/api-error';
import {
  PurchaseRequestQuery,
  PurchaseRequestStatus,
  PurchaseRequestSummary,
  purchaseRequestStatusTone
} from '../../../core/models/domain';
import { DEFAULT_PAGE_SIZE, PagedResponse, emptyPage } from '../../../core/models/paged-response';
import { PurchaseRequestService } from '../../../core/services/purchase-request.service';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { StatusBadgeComponent } from '../../../shared/components/status-badge/status-badge.component';
import { TableSkeletonComponent } from '../../../shared/components/table-skeleton/table-skeleton.component';

@Component({
  selector: 'app-purchase-request-list',
  standalone: true,
  imports: [
    DatePipe,
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatPaginatorModule,
    MatSelectModule,
    EmptyStateComponent,
    StatusBadgeComponent,
    TableSkeletonComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './purchase-request-list.component.html',
  styleUrl: './purchase-request-list.component.scss'
})
export class PurchaseRequestListComponent implements OnInit {
  private readonly service = inject(PurchaseRequestService);
  // Passed explicitly because ngOnInit is not an injection context. The
  // argument-less overload asserts that it is and throws NG0203 at runtime —
  // not at build time, which is why this went unnoticed until a screen was
  // opened.
  private readonly destroyRef = inject(DestroyRef);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly page = signal<PagedResponse<PurchaseRequestSummary>>(emptyPage());
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  readonly search = new FormControl('', { nonNullable: true });
  readonly status = new FormControl<PurchaseRequestStatus | null>(null);

  readonly statuses = [
    { value: PurchaseRequestStatus.Draft, label: 'Draft' },
    { value: PurchaseRequestStatus.Submitted, label: 'Submitted' },
    { value: PurchaseRequestStatus.Approved, label: 'Approved' },
    { value: PurchaseRequestStatus.Rejected, label: 'Rejected' },
    { value: PurchaseRequestStatus.Cancelled, label: 'Cancelled' }
  ];

  readonly tone = purchaseRequestStatusTone;
  readonly pageSizeOptions = [10, 20, 50, 100];

  private query: PurchaseRequestQuery = { pageNumber: 1, pageSize: DEFAULT_PAGE_SIZE };

  ngOnInit(): void {
    // Filters are seeded from the URL so a filtered view can be bookmarked,
    // shared, and survives a browser refresh.
    const params = this.route.snapshot.queryParamMap;

    this.query = {
      pageNumber: Number(params.get('page')) || 1,
      pageSize: Number(params.get('size')) || DEFAULT_PAGE_SIZE,
      search: params.get('search') ?? undefined,
      status: params.get('status') ? (Number(params.get('status')) as PurchaseRequestStatus) : undefined
    };

    this.search.setValue(this.query.search ?? '', { emitEvent: false });
    this.status.setValue(this.query.status ?? null, { emitEvent: false });

    // Debounced so typing does not fire a request per keystroke; distinct so
    // returning to the previous value does not refetch identical results.
    this.search.valueChanges
      .pipe(debounceTime(350), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef))
      .subscribe(value => this.applyFilter({ search: value || undefined }));

    this.status.valueChanges
      .pipe(startWith(this.status.value), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => undefined);

    this.load();
  }

  onStatusChange(value: PurchaseRequestStatus | null): void {
    this.applyFilter({ status: value ?? undefined });
  }

  onPage(event: PageEvent): void {
    this.query = {
      ...this.query,
      pageNumber: event.pageIndex + 1,
      pageSize: event.pageSize
    };

    this.syncUrl();
    this.load();
  }

  clearFilters(): void {
    this.search.setValue('', { emitEvent: false });
    this.status.setValue(null, { emitEvent: false });
    this.query = { pageNumber: 1, pageSize: this.query.pageSize };
    this.syncUrl();
    this.load();
  }

  hasFilters(): boolean {
    return Boolean(this.query.search || this.query.status);
  }

  open(request: PurchaseRequestSummary): void {
    this.router.navigate(['/procurement/requests', request.id]);
  }

  private applyFilter(patch: Partial<PurchaseRequestQuery>): void {
    // Any filter change returns to page 1 — staying on page 5 of a narrower
    // result set usually lands the user on an empty page.
    this.query = { ...this.query, ...patch, pageNumber: 1 };
    this.syncUrl();
    this.load();
  }

  private syncUrl(): void {
    this.router.navigate([], {
      relativeTo: this.route,
      replaceUrl: true,
      queryParams: {
        page: this.query.pageNumber === 1 ? null : this.query.pageNumber,
        size: this.query.pageSize === DEFAULT_PAGE_SIZE ? null : this.query.pageSize,
        search: this.query.search || null,
        status: this.query.status ?? null
      }
    });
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
