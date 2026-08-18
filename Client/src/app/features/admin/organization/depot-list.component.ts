import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';
import { forkJoin } from 'rxjs';

import { AuthStateService } from '../../../core/auth/auth-state.service';
import { CreateDepot } from '../../../core/models/admin';
import { ApiError } from '../../../core/models/api-error';
import { Depot, Division } from '../../../core/models/domain';
import { UserRole } from '../../../core/models/user-role';
import { AdminService } from '../../../core/services/admin.service';
import { InventoryService } from '../../../core/services/inventory.service';
import { NotificationService } from '../../../core/services/notification.service';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { TableSkeletonComponent } from '../../../shared/components/table-skeleton/table-skeleton.component';
import {
  OrganizationDialogComponent,
  OrganizationDialogData,
  OrganizationDialogResult
} from './organization-dialog.component';

/**
 * Depots, optionally narrowed to one division.
 *
 * The division filter is bound from the query string so the divisions screen can
 * link straight into it — and so a filtered view can be bookmarked, which a
 * component-local filter would not allow.
 */
@Component({
  selector: 'app-depot-list',
  standalone: true,
  imports: [
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatIconModule,
    MatSelectModule,
    EmptyStateComponent,
    TableSkeletonComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './depot-list.component.html',
  styleUrl: './organization-list.scss'
})
export class DepotListComponent {
  private readonly admin = inject(AdminService);
  private readonly inventory = inject(InventoryService);
  private readonly notifications = inject(NotificationService);
  private readonly authState = inject(AuthStateService);
  private readonly dialog = inject(MatDialog);

  /** Bound from ?divisionId= via withComponentInputBinding(). */
  readonly divisionId = input<string>('');

  readonly divisions = signal<Division[]>([]);
  readonly depots = signal<Depot[]>([]);
  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);

  /** Division managers create depots too, which is why this is not Admin-only. */
  readonly canCreate = computed(() =>
    this.authState.hasAnyRole([UserRole.Admin, UserRole.DivisionManager])
  );

  /** Local, so changing it does not re-fetch a list that is already in hand. */
  readonly selectedDivisionId = signal('');

  readonly visibleDepots = computed(() => {
    const divisionId = this.selectedDivisionId();
    const depots = this.depots();

    return divisionId ? depots.filter(depot => depot.divisionId === divisionId) : depots;
  });

  private readonly divisionNames = computed(
    () => new Map(this.divisions().map(division => [division.id, division.name]))
  );

  /** The URL seeds the filter once; after that the select owns it. */
  private filterSeeded = false;

  constructor() {
    // Deferred a tick because the load reads `divisionId`, and a signal input is
    // not populated until after the constructor has run.
    queueMicrotask(() => this.load());
  }

  divisionName(depot: Depot): string {
    // A depot cannot exist without a division, but the two lists are fetched
    // separately, so a name that has not arrived yet is not an error.
    return this.divisionNames().get(depot.divisionId) ?? '—';
  }

  onDivisionChange(divisionId: string): void {
    this.selectedDivisionId.set(divisionId);
  }

  addDepot(): void {
    this.dialog
      .open<OrganizationDialogComponent, OrganizationDialogData, OrganizationDialogResult>(
        OrganizationDialogComponent,
        {
          data: {
            kind: 'depot',
            divisions: this.divisions(),
            // Whatever the list is filtered to is almost certainly the division
            // being added to, so it starts there.
            divisionId: this.selectedDivisionId()
          },
          autoFocus: 'dialog'
        }
      )
      .afterClosed()
      .subscribe(result => {
        if (!result) {
          return;
        }

        this.busy.set(true);

        this.admin.createDepot(result as CreateDepot).subscribe({
          next: () => {
            this.notifications.success('Depot created.');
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

    forkJoin({
      divisions: this.inventory.getDivisions(),
      depots: this.inventory.getDepots()
    }).subscribe({
      next: ({ divisions, depots }) => {
        this.divisions.set(divisions);
        this.depots.set(depots);

        // Applied after the divisions land so an id from the URL that no longer
        // exists falls back to showing everything rather than an empty table.
        // Only on the first load: reloading after a create must not throw away
        // the filter the administrator has since chosen.
        if (!this.filterSeeded) {
          const requested = this.divisionId();

          this.selectedDivisionId.set(
            divisions.some(division => division.id === requested) ? requested : ''
          );

          this.filterSeeded = true;
        }

        this.loading.set(false);
      },
      error: (err: ApiError) => {
        this.error.set(err.message);
        this.loading.set(false);
      }
    });
  }
}
