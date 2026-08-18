import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { DatePipe, Location } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Observable } from 'rxjs';

import { AuthStateService } from '../../../core/auth/auth-state.service';
import { AssignRole, UserAssignment, UserDetail, assignmentScopeLabel } from '../../../core/models/admin';
import { ApiError } from '../../../core/models/api-error';
import { UserRole } from '../../../core/models/user-role';
import { AdminService } from '../../../core/services/admin.service';
import { NotificationService } from '../../../core/services/notification.service';
import {
  ConfirmDialogComponent,
  ConfirmDialogData,
  ConfirmDialogResult
} from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { StatusBadgeComponent } from '../../../shared/components/status-badge/status-badge.component';
import {
  RoleAssignmentDialogComponent,
  RoleAssignmentDialogData
} from './role-assignment-dialog.component';
import {
  ResetPasswordDialogComponent,
  ResetPasswordDialogData
} from './reset-password-dialog.component';

/**
 * One account: what it can do, and the four things an administrator can change.
 *
 * The lock-out rules are enforced by the server, which is the only place they can
 * be trusted. They are mirrored here as disabled buttons with a tooltip saying
 * why — a control that is always going to fail is worse than one that explains
 * itself before being pressed.
 */
@Component({
  selector: 'app-user-detail',
  standalone: true,
  imports: [
    DatePipe,
    RouterLink,
    MatButtonModule,
    MatDialogModule,
    MatIconModule,
    MatProgressSpinnerModule,
    MatTooltipModule,
    EmptyStateComponent,
    StatusBadgeComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './user-detail.component.html',
  styleUrl: './user-detail.component.scss'
})
export class UserDetailComponent {
  private readonly admin = inject(AdminService);
  private readonly notifications = inject(NotificationService);
  private readonly dialog = inject(MatDialog);
  private readonly authState = inject(AuthStateService);
  private readonly location = inject(Location);

  /** Bound from the route via withComponentInputBinding(). */
  readonly id = input.required<string>();

  readonly user = signal<UserDetail | null>(null);
  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);

  readonly scopeLabel = assignmentScopeLabel;

  readonly isSelf = computed(() => this.user()?.id === this.authState.user()?.id);

  /**
   * Why deactivation is unavailable, or null when it is available.
   *
   * Only the self-lock-out case can be answered from the client. "This is the
   * last administrator" needs a count the client does not have, so that one is
   * left to the server and surfaces as an error message.
   */
  readonly deactivateBlockedReason = computed(() =>
    this.isSelf() ? 'You cannot deactivate your own account.' : null
  );

  constructor() {
    // input.required is resolved by the time the first effect runs; loading here
    // keeps the fetch tied to the id rather than to a separate route subscription.
    queueMicrotask(() => this.load());
  }

  goBack(): void {
    this.location.back();
  }

  /** The last grant cannot be withdrawn — the server refuses, and so does this. */
  canWithdraw(assignment: UserAssignment): boolean {
    if ((this.user()?.assignments.length ?? 0) <= 1) {
      return false;
    }

    return !(this.isSelf() && assignment.roleName === UserRole.Admin);
  }

  withdrawBlockedReason(assignment: UserAssignment): string {
    if ((this.user()?.assignments.length ?? 0) <= 1) {
      return 'This is the only role. Deactivate the account instead of leaving it unable to sign in.';
    }

    return 'You cannot withdraw your own administrator role. Ask another administrator to do it.';
  }

  grantRole(): void {
    const user = this.user();

    if (!user) {
      return;
    }

    this.dialog
      .open<RoleAssignmentDialogComponent, RoleAssignmentDialogData, AssignRole>(
        RoleAssignmentDialogComponent,
        { data: { userName: user.userName }, width: '560px', autoFocus: 'dialog' }
      )
      .afterClosed()
      .subscribe(assignment => {
        if (!assignment) {
          return;
        }

        this.run(this.admin.assignRole(user.id, assignment), 'Role granted.');
      });
  }

  withdrawRole(assignment: UserAssignment): void {
    const scope = this.scopeLabel(assignment);

    this.confirmThen(
      {
        title: 'Withdraw this role?',
        message: scope
          ? `${assignment.roleName} for ${scope} will be withdrawn, and any active session will end.`
          : `${assignment.roleName} will be withdrawn, and any active session will end.`,
        confirmLabel: 'Withdraw',
        destructive: true
      },
      () => this.admin.removeAssignment(this.id(), assignment.id),
      'Role withdrawn.'
    );
  }

  deactivate(): void {
    this.confirmThen(
      {
        title: 'Deactivate this account?',
        message:
          'They will be signed out everywhere and will not be able to sign in. ' +
          'Their history stays attributable, and the account can be reactivated later.',
        confirmLabel: 'Deactivate',
        destructive: true
      },
      () => this.admin.setActive(this.id(), false),
      'Account deactivated.'
    );
  }

  activate(): void {
    this.run(this.admin.setActive(this.id(), true), 'Account activated.');
  }

  resetPassword(): void {
    const user = this.user();

    if (!user) {
      return;
    }

    this.dialog
      .open<ResetPasswordDialogComponent, ResetPasswordDialogData, string>(
        ResetPasswordDialogComponent,
        { data: { userName: user.userName }, width: '480px', autoFocus: 'dialog' }
      )
      .afterClosed()
      .subscribe(password => {
        if (!password) {
          return;
        }

        this.run(
          this.admin.resetPassword(user.id, password),
          'Password reset. Give them the new one — they are now signed out.'
        );
      });
  }

  private confirmThen(
    data: ConfirmDialogData,
    action: () => Observable<void>,
    successMessage: string
  ): void {
    this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, ConfirmDialogResult>(
        ConfirmDialogComponent,
        { data, width: '440px', autoFocus: 'dialog' }
      )
      .afterClosed()
      .subscribe(result => {
        if (result?.confirmed) {
          this.run(action(), successMessage);
        }
      });
  }

  private run(action: Observable<unknown>, successMessage: string): void {
    this.busy.set(true);

    action.subscribe({
      next: () => {
        this.notifications.success(successMessage);
        this.busy.set(false);
        // Reload rather than patch: the server decides what the account now
        // holds, and guessing would drift from it.
        this.load();
      },
      error: (err: ApiError) => {
        this.notifications.error(err);
        this.busy.set(false);
      }
    });
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.admin.getUser(this.id()).subscribe({
      next: user => {
        this.user.set(user);
        this.loading.set(false);
      },
      error: (err: ApiError) => {
        this.error.set(err.message);
        this.loading.set(false);
      }
    });
  }
}
