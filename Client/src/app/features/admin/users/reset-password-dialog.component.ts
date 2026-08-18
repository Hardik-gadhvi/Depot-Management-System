import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import {
  MAT_DIALOG_DATA,
  MatDialogModule,
  MatDialogRef
} from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';

export interface ResetPasswordDialogData {
  userName: string;
}

/**
 * Setting a new password on someone else's account.
 *
 * The administrator types it rather than the app generating one, so the value can
 * be handed over out of band. The warning about sessions ending is stated up
 * front because it is the visible consequence: the person is signed out.
 */
@Component({
  selector: 'app-reset-password-dialog',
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
    <h2 mat-dialog-title>Reset password</h2>

    <mat-dialog-content>
      <p class="reset__lead">
        {{ data.userName }} will be signed out everywhere and will need this password
        to sign in again.
      </p>

      <mat-form-field appearance="outline" class="reset__field">
        <mat-label>New password</mat-label>
        <input
          matInput
          [type]="visible() ? 'text' : 'password'"
          [formControl]="password"
          autocomplete="new-password"
          cdkFocusInitial
        />
        <button
          mat-icon-button
          matSuffix
          type="button"
          (click)="toggle()"
          [attr.aria-label]="visible() ? 'Hide password' : 'Show password'"
        >
          <mat-icon>{{ visible() ? 'visibility_off' : 'visibility' }}</mat-icon>
        </button>

        @if (password.touched && password.invalid) {
          <mat-error>
            At least {{ minimumLength }} characters, with an uppercase letter,
            a lowercase letter and a digit.
          </mat-error>
        } @else {
          <mat-hint>
            At least {{ minimumLength }} characters, with an uppercase letter,
            a lowercase letter and a digit.
          </mat-hint>
        }
      </mat-form-field>
    </mat-dialog-content>

    <mat-dialog-actions align="end">
      <button mat-button (click)="dialogRef.close()">Cancel</button>
      <button mat-flat-button color="primary" [disabled]="password.invalid" (click)="confirm()">
        Reset password
      </button>
    </mat-dialog-actions>
  `,
  styles: [`
    .reset__lead {
      margin-bottom: var(--dms-space-4);
      color: var(--dms-text-secondary);
      max-width: 44ch;
    }

    .reset__field {
      width: 100%;
      min-width: min(400px, 70vw);
    }
  `]
})
export class ResetPasswordDialogComponent {
  private readonly formBuilder = inject(FormBuilder);

  readonly dialogRef = inject(MatDialogRef<ResetPasswordDialogComponent, string>);
  readonly data = inject<ResetPasswordDialogData>(MAT_DIALOG_DATA);

  /** Mirrors the server's rule, so the requirement is shown before it is failed. */
  readonly minimumLength = 10;

  readonly visible = signal(false);

  readonly password = this.formBuilder.nonNullable.control('', [
    Validators.required,
    Validators.minLength(this.minimumLength),
    Validators.maxLength(128),
    Validators.pattern(/^(?=.*[A-Z])(?=.*[a-z])(?=.*\d).+$/)
  ]);

  toggle(): void {
    this.visible.update(visible => !visible);
  }

  confirm(): void {
    if (this.password.invalid) {
      this.password.markAsTouched();
      return;
    }

    this.dialogRef.close(this.password.value);
  }
}
