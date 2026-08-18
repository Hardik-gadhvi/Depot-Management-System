import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { forkJoin } from 'rxjs';

import { AuthStateService } from '../../../core/auth/auth-state.service';
import { CreateDivision } from '../../../core/models/admin';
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
 * Divisions, with the number of depots each one holds.
 *
 * Unpaged, because `/api/divisions` is unpaged — there are a handful of these and
 * a paginator would be furniture. The depot count comes from loading both lists
 * together and counting client-side: one extra small request, against adding a
 * count to an endpoint that every screen in the app calls for its dropdowns.
 */
@Component({
  selector: 'app-division-list',
  standalone: true,
  imports: [
    MatButtonModule,
    MatDialogModule,
    MatIconModule,
    EmptyStateComponent,
    TableSkeletonComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './division-list.component.html',
  styleUrl: './organization-list.scss'
})
export class DivisionListComponent {
  private readonly admin = inject(AdminService);
  private readonly inventory = inject(InventoryService);
  private readonly notifications = inject(NotificationService);
  private readonly authState = inject(AuthStateService);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);

  readonly divisions = signal<Division[]>([]);
  readonly depots = signal<Depot[]>([]);
  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);

  /** Creating a division is Admin-only; the server says so too. */
  readonly canCreate = computed(() => this.authState.hasAnyRole([UserRole.Admin]));

  private readonly depotCounts = computed(() => {
    const counts = new Map<string, number>();

    for (const depot of this.depots()) {
      counts.set(depot.divisionId, (counts.get(depot.divisionId) ?? 0) + 1);
    }

    return counts;
  });

  constructor() {
    this.load();
  }

  depotCount(division: Division): number {
    return this.depotCounts().get(division.id) ?? 0;
  }

  /** A division with no depots cannot receive stock, so it is worth pointing out. */
  openDepots(division: Division): void {
    this.router.navigate(['/admin/depots'], { queryParams: { divisionId: division.id } });
  }

  addDivision(): void {
    this.dialog
      .open<OrganizationDialogComponent, OrganizationDialogData, OrganizationDialogResult>(
        OrganizationDialogComponent,
        { data: { kind: 'division' }, autoFocus: 'dialog' }
      )
      .afterClosed()
      .subscribe(result => {
        if (!result) {
          return;
        }

        this.busy.set(true);

        this.admin.createDivision(result as CreateDivision).subscribe({
          next: () => {
            this.notifications.success('Division created.');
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
        this.loading.set(false);
      },
      error: (err: ApiError) => {
        this.error.set(err.message);
        this.loading.set(false);
      }
    });
  }
}
