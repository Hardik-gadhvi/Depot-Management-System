import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';

import { AuthStateService } from '../../../core/auth/auth-state.service';
import { ApiError } from '../../../core/models/api-error';
import { CreatePartCategory, PartCategory } from '../../../core/models/domain';
import { UserRole } from '../../../core/models/user-role';
import { InventoryService } from '../../../core/services/inventory.service';
import { NotificationService } from '../../../core/services/notification.service';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { TableSkeletonComponent } from '../../../shared/components/table-skeleton/table-skeleton.component';
import { CategoryDialogComponent, CategoryDialogData } from './category-dialog.component';

/**
 * One row of the flattened tree.
 *
 * `totalPartCount` includes descendants; `partCount` does not. Both are carried
 * so the screen can show the second only where it differs from the first.
 */
export interface CategoryRow {
  id: string;
  name: string;
  depth: number;
  partCount: number;
  totalPartCount: number;
  hasChildren: boolean;
  /** Every ancestor, so collapsing a parent can hide a whole branch cheaply. */
  ancestorIds: string[];
}

/**
 * The part category hierarchy.
 *
 * The tree is flattened into indented rows rather than rendered recursively.
 * A self-referencing component needs a template-outlet dance to compile at all,
 * and every later want — collapsing a branch, keyboard order, virtualising a long
 * list — is straightforward over a flat array and awkward over a nested one.
 */
@Component({
  selector: 'app-category-list',
  standalone: true,
  imports: [
    MatButtonModule,
    MatDialogModule,
    MatIconModule,
    MatTooltipModule,
    EmptyStateComponent,
    TableSkeletonComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './category-list.component.html',
  styleUrl: './category-list.component.scss'
})
export class CategoryListComponent {
  private readonly inventory = inject(InventoryService);
  private readonly notifications = inject(NotificationService);
  private readonly dialog = inject(MatDialog);
  private readonly authState = inject(AuthStateService);
  private readonly router = inject(Router);

  readonly tree = signal<PartCategory[]>([]);
  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);

  private readonly collapsed = signal<ReadonlySet<string>>(new Set());

  /** Menu visibility only — the API enforces the same rule independently. */
  readonly canAdd = computed(() =>
    this.authState.hasAnyRole([UserRole.Admin, UserRole.DivisionManager])
  );

  readonly rows = computed(() => flatten(this.tree()));

  readonly visibleRows = computed(() => {
    const collapsed = this.collapsed();

    // A row is hidden when any ancestor is collapsed, not merely its parent —
    // otherwise collapsing a grandparent leaves its grandchildren on screen.
    return this.rows().filter(row => !row.ancestorIds.some(id => collapsed.has(id)));
  });

  readonly totalCategories = computed(() => this.rows().length);

  constructor() {
    this.load();
  }

  isCollapsed(row: CategoryRow): boolean {
    return this.collapsed().has(row.id);
  }

  toggle(row: CategoryRow): void {
    this.collapsed.update(current => {
      const next = new Set(current);
      next.has(row.id) ? next.delete(row.id) : next.add(row.id);
      return next;
    });
  }

  /** The parts in a category are the reason to look at one. */
  openParts(row: CategoryRow): void {
    this.router.navigate(['/inventory/parts'], { queryParams: { categoryId: row.id } });
  }

  add(parent?: CategoryRow): void {
    const data: CategoryDialogData = {
      parentId: parent?.id,
      parentName: parent?.name,
      options: this.rows()
    };

    this.dialog
      .open<CategoryDialogComponent, CategoryDialogData, CreatePartCategory>(
        CategoryDialogComponent,
        { data, width: '480px', autoFocus: 'dialog' }
      )
      .afterClosed()
      .subscribe(category => {
        if (!category) {
          return;
        }

        this.busy.set(true);

        this.inventory.createCategory(category).subscribe({
          next: () => {
            this.notifications.success('Category added.');
            this.busy.set(false);
            this.load();
          },
          error: (err: ApiError) => {
            this.notifications.error(err);
            this.busy.set(false);
          }
        });
      });
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.inventory.getCategoryTree().subscribe({
      next: tree => {
        this.tree.set(tree);
        this.loading.set(false);
      },
      error: (err: ApiError) => {
        this.error.set(err.message);
        this.loading.set(false);
      }
    });
  }
}

/**
 * Depth-first, so the flat array reads top to bottom exactly as the tree does.
 * The rolled-up count is accumulated on the way back up rather than by walking
 * each subtree again per node.
 */
function flatten(tree: PartCategory[]): CategoryRow[] {
  const rows: CategoryRow[] = [];

  const visit = (node: PartCategory, depth: number, ancestorIds: string[]): number => {
    const row: CategoryRow = {
      id: node.id,
      name: node.name,
      depth,
      partCount: node.partCount,
      totalPartCount: node.partCount,
      hasChildren: node.children.length > 0,
      ancestorIds
    };

    rows.push(row);

    for (const child of node.children) {
      row.totalPartCount += visit(child, depth + 1, [...ancestorIds, node.id]);
    }

    return row.totalPartCount;
  };

  for (const root of tree) {
    visit(root, 0, []);
  }

  return rows;
}
