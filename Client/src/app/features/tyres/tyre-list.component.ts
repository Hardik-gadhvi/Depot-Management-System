import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatSelectModule } from '@angular/material/select';
import { MatTooltipModule } from '@angular/material/tooltip';
import { debounceTime, distinctUntilChanged } from 'rxjs';

import { AuthStateService } from '../../core/auth/auth-state.service';
import { ApiError } from '../../core/models/api-error';
import { Depot } from '../../core/models/domain';
import { DEFAULT_PAGE_SIZE, PagedResponse, emptyPage } from '../../core/models/paged-response';
import { CreateTyre, Tyre, TyreQuery, TyreStatus, isWarrantyExpired, tyreStatusTone } from '../../core/models/tyres';
import { UserRole } from '../../core/models/user-role';
import { InventoryService } from '../../core/services/inventory.service';
import { NotificationService } from '../../core/services/notification.service';
import { TyreService } from '../../core/services/tyre.service';
import { EmptyStateComponent } from '../../shared/components/empty-state/empty-state.component';
import { StatusBadgeComponent } from '../../shared/components/status-badge/status-badge.component';
import { TableSkeletonComponent } from '../../shared/components/table-skeleton/table-skeleton.component';
import { TyreDialogComponent } from './tyre-dialog.component';

@Component({
  selector: 'app-tyre-list',
  standalone: true,
  imports: [
    DatePipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatDialogModule,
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
  templateUrl: './tyre-list.component.html',
  styleUrl: './tyre-list.component.scss'
})
export class TyreListComponent implements OnInit {
  private readonly tyres = inject(TyreService);
  private readonly inventory = inject(InventoryService);
  private readonly notifications = inject(NotificationService);
  private readonly dialog = inject(MatDialog);
  private readonly authState = inject(AuthStateService);
  private readonly router = inject(Router);
  // Passed explicitly because ngOnInit is not an injection context — the bare
  // takeUntilDestroyed() overload asserts that it is.
  private readonly destroyRef = inject(DestroyRef);

  readonly page = signal<PagedResponse<Tyre>>(emptyPage());
  readonly depots = signal<Depot[]>([]);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  readonly search = new FormControl('', { nonNullable: true });
  readonly pageSizeOptions = [10, 20, 50, 100];

  readonly tone = tyreStatusTone;
  readonly expired = isWarrantyExpired;

  readonly statuses = [
    { value: TyreStatus.InStock, label: 'In stock' },
    { value: TyreStatus.Fitted, label: 'Fitted' },
    { value: TyreStatus.Scrapped, label: 'Scrapped' }
  ];

  /** Menu visibility only — the API enforces the same rule independently. */
  readonly canAdd = computed(() =>
    this.authState.hasAnyRole([UserRole.Admin, UserRole.DepotManager])
  );

  /**
   * Bound from ?status= and ?warranty= via withComponentInputBinding(), so the
   * attention bell can send someone straight to "fitted tyres out of warranty"
   * rather than to an unfiltered register.
   */
  readonly statusParam = input<string>('', { alias: 'status' });
  readonly warrantyParam = input<string>('', { alias: 'warranty' });

  statusFilter: TyreStatus | '' = '';
  depotFilter = '';
  warrantyFilter: '' | 'expired' | 'valid' = '';

  private query: TyreQuery = { pageNumber: 1, pageSize: DEFAULT_PAGE_SIZE, sortBy: 'number' };

  ngOnInit(): void {
    // Signal inputs are populated by the time ngOnInit runs, so the incoming
    // filters are applied before the first request rather than causing a second.
    const status = Number(this.statusParam());

    // A junk value filters nothing rather than filtering to NaN.
    if (this.statusParam() && TyreStatus[status] !== undefined) {
      this.statusFilter = status as TyreStatus;
      this.query = { ...this.query, status: this.statusFilter };
    }

    if (this.warrantyParam() === 'expired' || this.warrantyParam() === 'valid') {
      this.warrantyFilter = this.warrantyParam() as 'expired' | 'valid';
      this.query = { ...this.query, warrantyExpired: this.warrantyFilter === 'expired' };
    }

    this.search.valueChanges
      .pipe(debounceTime(350), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef))
      .subscribe(value => this.applyFilter({ search: value || undefined }));

    // A depot manager gets one depot back, so the filter quietly becomes a label.
    this.inventory.getDepots().subscribe({
      next: depots => this.depots.set(depots),
      error: () => this.depots.set([])
    });

    this.load();
  }

  onStatusChange(value: TyreStatus | ''): void {
    this.statusFilter = value;
    this.applyFilter({ status: value === '' ? undefined : value });
  }

  onDepotChange(value: string): void {
    this.depotFilter = value;
    this.applyFilter({ depotId: value || undefined });
  }

  onWarrantyChange(value: '' | 'expired' | 'valid'): void {
    this.warrantyFilter = value;
    this.applyFilter({ warrantyExpired: value === '' ? undefined : value === 'expired' });
  }

  onPage(event: PageEvent): void {
    this.query = { ...this.query, pageNumber: event.pageIndex + 1, pageSize: event.pageSize };
    this.load();
  }

  sortBy(column: string): void {
    // Clicking the active column flips direction; a new column starts ascending.
    const sortDescending = this.query.sortBy === column ? !this.query.sortDescending : false;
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
    return Boolean(
      this.query.search ||
      this.query.depotId ||
      this.query.status !== undefined ||
      this.query.warrantyExpired !== undefined
    );
  }

  open(tyre: Tyre): void {
    this.router.navigate(['/tyres', tyre.id]);
  }

  add(): void {
    this.dialog
      .open<TyreDialogComponent, { depots: Depot[] }, CreateTyre>(TyreDialogComponent, {
        data: { depots: this.depots() },
        width: '520px',
        autoFocus: 'dialog'
      })
      .afterClosed()
      .subscribe(tyre => {
        if (!tyre) {
          return;
        }

        this.tyres.create(tyre).subscribe({
          next: () => {
            this.notifications.success('Tyre added to stock.');
            this.load();
          },
          error: (err: ApiError) => this.notifications.error(err)
        });
      });
  }

  private applyFilter(patch: Partial<TyreQuery>): void {
    this.query = { ...this.query, ...patch, pageNumber: 1 };
    this.load();
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.tyres.search(this.query).subscribe({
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
