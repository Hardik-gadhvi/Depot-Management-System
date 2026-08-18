import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, input, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { debounceTime, distinctUntilChanged } from 'rxjs';

import { ApiError } from '../../../core/models/api-error';
import { Part, PartQuery } from '../../../core/models/domain';
import { DEFAULT_PAGE_SIZE, PagedResponse, emptyPage } from '../../../core/models/paged-response';
import { InventoryService } from '../../../core/services/inventory.service';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { TableSkeletonComponent } from '../../../shared/components/table-skeleton/table-skeleton.component';

@Component({
  selector: 'app-part-list',
  standalone: true,
  imports: [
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
  templateUrl: './part-list.component.html',
  styleUrl: '../stock/stock-overview.component.scss'
})
export class PartListComponent implements OnInit {
  private readonly inventory = inject(InventoryService);
  // Passed explicitly because ngOnInit is not an injection context — the bare
  // takeUntilDestroyed() overload asserts that it is.
  private readonly destroyRef = inject(DestroyRef);

  readonly page = signal<PagedResponse<Part>>(emptyPage());
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  readonly search = new FormControl('', { nonNullable: true });
  readonly pageSizeOptions = [10, 20, 50, 100];

  /**
   * Bound from ?categoryId= via withComponentInputBinding(), so a count on the
   * categories screen leads to the parts behind it.
   */
  readonly categoryId = input<string>('');

  /**
   * Bound from ?search= as well, because a part has no detail screen — the search
   * palette sends the user here filtered to the code they picked.
   */
  readonly initialSearch = input<string>('', { alias: 'search' });

  private query: PartQuery = { pageNumber: 1, pageSize: DEFAULT_PAGE_SIZE, sortBy: 'code' };

  ngOnInit(): void {
    // Signal inputs are populated by the time ngOnInit runs, so the incoming
    // filter is applied before the first request rather than causing a second.
    this.query = {
      ...this.query,
      categoryId: this.categoryId() || undefined,
      search: this.initialSearch() || undefined
    };

    // Seeded without firing valueChanges: the query above already carries the
    // term, and emitting here would run the same search a second time.
    if (this.initialSearch()) {
      this.search.setValue(this.initialSearch(), { emitEvent: false });
    }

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
    return Boolean(this.query.search || this.query.categoryId);
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.inventory.searchParts(this.query).subscribe({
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
