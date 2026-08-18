import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatSelectModule } from '@angular/material/select';
import { debounceTime, distinctUntilChanged } from 'rxjs';

import { Role, UserListItem, UserQuery } from '../../../core/models/admin';
import { ApiError } from '../../../core/models/api-error';
import { DEFAULT_PAGE_SIZE, PagedResponse, emptyPage } from '../../../core/models/paged-response';
import { AdminService } from '../../../core/services/admin.service';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { StatusBadgeComponent } from '../../../shared/components/status-badge/status-badge.component';
import { TableSkeletonComponent } from '../../../shared/components/table-skeleton/table-skeleton.component';

/** The status filter, as three explicit choices rather than a tri-state boolean. */
type ActiveFilter = 'all' | 'active' | 'inactive';

@Component({
  selector: 'app-user-list',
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
  templateUrl: './user-list.component.html',
  styleUrl: './user-list.component.scss'
})
export class UserListComponent implements OnInit {
  private readonly admin = inject(AdminService);
  private readonly router = inject(Router);
  // Passed explicitly because ngOnInit is not an injection context — the bare
  // takeUntilDestroyed() overload asserts that it is.
  private readonly destroyRef = inject(DestroyRef);

  readonly page = signal<PagedResponse<UserListItem>>(emptyPage());
  readonly roles = signal<Role[]>([]);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  readonly search = new FormControl('', { nonNullable: true });
  readonly pageSizeOptions = [10, 20, 50, 100];

  /**
   * Bound from ?roleId= via withComponentInputBinding(), so the roles screen can
   * link straight to "who holds this" and a filtered list can be bookmarked.
   */
  readonly roleId = input<string>('');

  activeFilter: ActiveFilter = 'all';
  roleFilter = '';

  private query: UserQuery = { pageNumber: 1, pageSize: DEFAULT_PAGE_SIZE, sortBy: 'name' };

  ngOnInit(): void {
    // Signal inputs are populated by the time ngOnInit runs, so the incoming
    // filter is applied before the first request rather than causing a second.
    this.roleFilter = this.roleId();
    this.query = { ...this.query, roleId: this.roleFilter || undefined };

    this.search.valueChanges
      .pipe(debounceTime(350), distinctUntilChanged(), takeUntilDestroyed(this.destroyRef))
      .subscribe(value => {
        this.query = { ...this.query, search: value || undefined, pageNumber: 1 };
        this.load();
      });

    this.admin.getRoles().subscribe({
      next: roles => this.roles.set(roles),
      // A missing role list costs the filter, not the screen, so it is not
      // allowed to blank out the table.
      error: () => this.roles.set([])
    });

    this.load();
  }

  open(user: UserListItem): void {
    this.router.navigate(['/admin/users', user.id]);
  }

  onStatusChange(value: ActiveFilter): void {
    this.activeFilter = value;
    this.query = {
      ...this.query,
      isActive: value === 'all' ? undefined : value === 'active',
      pageNumber: 1
    };
    this.load();
  }

  onRoleChange(roleId: string): void {
    this.roleFilter = roleId;
    this.query = { ...this.query, roleId: roleId || undefined, pageNumber: 1 };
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
    return Boolean(this.query.search || this.query.roleId || this.query.isActive !== undefined);
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.admin.searchUsers(this.query).subscribe({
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
