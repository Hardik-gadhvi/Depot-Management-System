import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';

import { CreateRole, Role, isBuiltInRole, roleScopeLabel } from '../../../core/models/admin';
import { ApiError } from '../../../core/models/api-error';
import { AdminService } from '../../../core/services/admin.service';
import { NotificationService } from '../../../core/services/notification.service';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { TableSkeletonComponent } from '../../../shared/components/table-skeleton/table-skeleton.component';
import { RoleDialogComponent } from './role-dialog.component';

/**
 * Roles, and how far each one's authority reaches.
 *
 * There is no user count here. The roles list is cached reference data that
 * every screen pulls for its dropdowns, and a count changes far more often than
 * the list does — caching it would serve stale numbers. The row links into the
 * users list filtered by that role instead, which is both live and somewhere the
 * administrator can act.
 */
@Component({
  selector: 'app-role-list',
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
  templateUrl: './role-list.component.html',
  styleUrl: './role-list.component.scss'
})
export class RoleListComponent {
  private readonly admin = inject(AdminService);
  private readonly notifications = inject(NotificationService);
  private readonly dialog = inject(MatDialog);
  private readonly router = inject(Router);

  readonly roles = signal<Role[]>([]);
  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);

  readonly scopeLabel = roleScopeLabel;
  readonly isBuiltIn = isBuiltInRole;

  constructor() {
    this.load();
  }

  /** Who holds this role — answered by the users list, which is already filtered. */
  openUsers(role: Role): void {
    this.router.navigate(['/admin/users'], { queryParams: { roleId: role.id } });
  }

  addRole(): void {
    this.dialog
      .open<RoleDialogComponent, undefined, CreateRole>(RoleDialogComponent, {
        autoFocus: 'dialog'
      })
      .afterClosed()
      .subscribe(result => {
        if (!result) {
          return;
        }

        this.busy.set(true);

        this.admin.createRole(result).subscribe({
          next: () => {
            this.notifications.success(
              'Role created. It grants nothing until the code recognises it.'
            );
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

    this.admin.getRoles().subscribe({
      next: roles => {
        this.roles.set(roles);
        this.loading.set(false);
      },
      error: (err: ApiError) => {
        this.error.set(err.message);
        this.loading.set(false);
      }
    });
  }
}
