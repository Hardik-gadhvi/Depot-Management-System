import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatSelectModule } from '@angular/material/select';
import { debounceTime, distinctUntilChanged } from 'rxjs';

import { ApiError } from '../../core/models/api-error';
import { Depot } from '../../core/models/domain';
import { DEFAULT_PAGE_SIZE, PagedResponse, emptyPage } from '../../core/models/paged-response';
import { TyreInstallation, TyreInstallationQuery } from '../../core/models/tyres';
import { InventoryService } from '../../core/services/inventory.service';
import { TyreService } from '../../core/services/tyre.service';
import { EmptyStateComponent } from '../../shared/components/empty-state/empty-state.component';
import { TableSkeletonComponent } from '../../shared/components/table-skeleton/table-skeleton.component';

/** What the list is showing: everything, what is on the road, or what came off. */
type PeriodFilter = 'all' | 'current' | 'past';

/**
 * Installations across every tyre — the fleet view.
 *
 * The tyre register answers "where is this tyre"; this answers "what is on that
 * vehicle", which is the question asked at the workshop door.
 */
@Component({
  selector: 'app-installation-list',
  standalone: true,
  imports: [
    DatePipe,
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
  templateUrl: './installation-list.component.html',
  styleUrl: './installation-list.component.scss'
})
export class InstallationListComponent implements OnInit {
  private readonly tyres = inject(TyreService);
  private readonly inventory = inject(InventoryService);
  private readonly router = inject(Router);
  // Passed explicitly because ngOnInit is not an injection context — the bare
  // takeUntilDestroyed() overload asserts that it is.
  private readonly destroyRef = inject(DestroyRef);

  readonly page = signal<PagedResponse<TyreInstallation>>(emptyPage());
  readonly depots = signal<Depot[]>([]);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  readonly search = new FormControl('', { nonNullable: true });
  readonly pageSizeOptions = [10, 20, 50, 100];

  // Defaults to what is on the road: a history of everything ever fitted is
  // rarely the question, and it grows without bound.
  period: PeriodFilter = 'current';
  depotFilter = '';

  private query: TyreInstallationQuery = {
    pageNumber: 1,
    pageSize: DEFAULT_PAGE_SIZE,
    current: true
  };

  ngOnInit(): void {
    this.search.valueChanges
      .pipe(debounceTime(350), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef))
      .subscribe(value => this.applyFilter({ search: value || undefined }));

    this.inventory.getDepots().subscribe({
      next: depots => this.depots.set(depots),
      error: () => this.depots.set([])
    });

    this.load();
  }

  onPeriodChange(value: PeriodFilter): void {
    this.period = value;
    this.applyFilter({ current: value === 'all' ? undefined : value === 'current' });
  }

  onDepotChange(value: string): void {
    this.depotFilter = value;
    this.applyFilter({ depotId: value || undefined });
  }

  onPage(event: PageEvent): void {
    this.query = { ...this.query, pageNumber: event.pageIndex + 1, pageSize: event.pageSize };
    this.load();
  }

  openTyre(row: TyreInstallation): void {
    this.router.navigate(['/tyres', row.tyreId]);
  }

  hasFilters(): boolean {
    return Boolean(this.query.search || this.query.depotId || this.query.current !== undefined);
  }

  private applyFilter(patch: Partial<TyreInstallationQuery>): void {
    this.query = { ...this.query, ...patch, pageNumber: 1 };
    this.load();
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.tyres.searchInstallations(this.query).subscribe({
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
