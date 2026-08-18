import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';

import { CreateRole, ROLE_NAME_MAX_LENGTH } from '../../../core/models/admin';

/**
 * Creating a role.
 *
 * The warning is the important part of this dialog. Every authorization check in
 * the API names one of the three built-in roles, so a new role grants sign-in and
 * nothing more until someone writes code that recognises it. Presenting the form
 * without saying that would be selling a permission the system does not have.
 */
@Component({
  selector: 'app-role-dialog',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h2 mat-dialog-title>Add role</h2>

    <mat-dialog-content>
      <div class="role-dialog__warning" role="note">
        <mat-icon>info</mat-icon>
        <div>
          <strong>A new role grants no permissions on its own.</strong>
          <p>
            Every check in the system names Admin, DivisionManager or DepotManager.
            Someone holding only a new role can sign in and read the screens that are
            open to any signed-in user, and nothing more, until the role is wired into
            the code.
          </p>
        </div>
      </div>

      <mat-form-field appearance="outline" class="role-dialog__field">
        <mat-label>Role name</mat-label>
        <input matInput [formControl]="name" cdkFocusInitial autocomplete="off" />
        @if (name.touched && name.invalid) {
          <mat-error>Give the role a name of up to {{ maxNameLength }} characters.</mat-error>
        } @else {
          <mat-hint>Written the way it appears in code, e.g. StoreKeeper.</mat-hint>
        }
      </mat-form-field>
    </mat-dialog-content>

    <mat-dialog-actions align="end">
      <button mat-button (click)="dialogRef.close()">Cancel</button>
      <button mat-flat-button color="primary" [disabled]="name.invalid" (click)="save()">
        Add role
      </button>
    </mat-dialog-actions>
  `,
  styles: [`
    mat-dialog-content {
      min-width: min(460px, 76vw);
    }

    .role-dialog__warning {
      display: flex;
      align-items: flex-start;
      gap: var(--dms-space-2);
      margin-bottom: var(--dms-space-5);
      padding: var(--dms-space-3) var(--dms-space-4);
      border-radius: var(--dms-radius-md);

      background-color: var(--dms-info-bg);
      border: 1px solid var(--dms-info-border);
      color: var(--dms-info);
      font-size: var(--dms-text-sm);

      .mat-icon {
        flex-shrink: 0;
        width: 18px;
        height: 18px;
        font-size: 18px;
      }

      p {
        margin-top: var(--dms-space-1);
        color: var(--dms-text-secondary);
        font-size: var(--dms-text-xs);
      }
    }

    .role-dialog__field {
      width: 100%;
    }
  `]
})
export class RoleDialogComponent {
  private readonly formBuilder = inject(FormBuilder);

  readonly dialogRef = inject(MatDialogRef<RoleDialogComponent, CreateRole>);

  readonly maxNameLength = ROLE_NAME_MAX_LENGTH;

  readonly name = this.formBuilder.nonNullable.control('', [
    Validators.required,
    Validators.maxLength(ROLE_NAME_MAX_LENGTH)
  ]);

  save(): void {
    if (this.name.invalid) {
      this.name.markAsTouched();
      return;
    }

    this.dialogRef.close({ name: this.name.value.trim() });
  }
}
