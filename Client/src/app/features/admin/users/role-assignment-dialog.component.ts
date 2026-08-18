import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import {
  MAT_DIALOG_DATA,
  MatDialogModule,
  MatDialogRef
} from '@angular/material/dialog';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { forkJoin } from 'rxjs';

import { AssignRole, Role } from '../../../core/models/admin';
import { ApiError } from '../../../core/models/api-error';
import { Depot, Division } from '../../../core/models/domain';
import { AdminService } from '../../../core/services/admin.service';
import { InventoryService } from '../../../core/services/inventory.service';
import { NotificationService } from '../../../core/services/notification.service';
import { RoleScopeFieldsComponent } from './role-scope-fields.component';
import { createRoleAssignmentGroup, toAssignRole } from './role-assignment.form';

export interface RoleAssignmentDialogData {
  userName: string;
}

/**
 * Granting an extra role to an existing account.
 *
 * A dialog rather than a page: it is one decision taken from the user's detail
 * screen, and sending the administrator somewhere else would lose the context of
 * the grants they were just looking at.
 */
@Component({
  selector: 'app-role-assignment-dialog',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatDialogModule,
    MatProgressSpinnerModule,
    RoleScopeFieldsComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h2 mat-dialog-title>Grant a role</h2>

    <mat-dialog-content>
      <p class="grant__lead">What should {{ data.userName }} be able to do?</p>

      @if (loading()) {
        <div class="grant__loading">
          <mat-spinner diameter="28" />
        </div>
      } @else {
        <app-role-scope-fields
          [form]="form"
          [roles]="roles()"
          [divisions]="divisions()"
          [depots]="depots()"
        />
      }
    </mat-dialog-content>

    <mat-dialog-actions align="end">
      <button mat-button (click)="dialogRef.close()">Cancel</button>
      <button
        mat-flat-button
        color="primary"
        [disabled]="loading() || form.invalid"
        (click)="grant()"
      >
        Grant role
      </button>
    </mat-dialog-actions>
  `,
  styles: [`
    .grant__lead {
      margin-bottom: var(--dms-space-4);
      color: var(--dms-text-secondary);
      max-width: 44ch;
    }

    .grant__loading {
      display: flex;
      justify-content: center;
      padding: var(--dms-space-6);
    }

    mat-dialog-content {
      min-width: min(480px, 80vw);
    }
  `]
})
export class RoleAssignmentDialogComponent {
  private readonly formBuilder = inject(FormBuilder);
  private readonly admin = inject(AdminService);
  private readonly inventory = inject(InventoryService);
  private readonly notifications = inject(NotificationService);

  readonly dialogRef = inject(MatDialogRef<RoleAssignmentDialogComponent, AssignRole>);
  readonly data = inject<RoleAssignmentDialogData>(MAT_DIALOG_DATA);

  readonly roles = signal<Role[]>([]);
  readonly divisions = signal<Division[]>([]);
  readonly depots = signal<Depot[]>([]);
  readonly loading = signal(true);

  readonly form = createRoleAssignmentGroup(this.formBuilder);

  constructor() {
    forkJoin({
      roles: this.admin.getRoles(),
      divisions: this.inventory.getDivisions(),
      depots: this.inventory.getDepots()
    }).subscribe({
      next: ({ roles, divisions, depots }) => {
        this.roles.set(roles);
        this.divisions.set(divisions);
        this.depots.set(depots);
        this.loading.set(false);
      },
      error: (err: ApiError) => {
        this.notifications.error(err);
        this.dialogRef.close();
      }
    });
  }

  /**
   * Closes with the payload rather than calling the API here. The detail page
   * owns the user and has to reload afterwards either way, so leaving the call
   * to it keeps one place responsible for the screen's state.
   */
  grant(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.dialogRef.close(toAssignRole(this.form.getRawValue()));
  }
}
