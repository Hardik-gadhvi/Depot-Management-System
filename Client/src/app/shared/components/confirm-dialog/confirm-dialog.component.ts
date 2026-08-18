import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import {
  MAT_DIALOG_DATA,
  MatDialogModule,
  MatDialogRef
} from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';

export interface ConfirmDialogData {
  title: string;
  message: string;
  confirmLabel?: string;
  cancelLabel?: string;
  /** Styles the confirm button as destructive. */
  destructive?: boolean;
  /** When set, the user must type a reason and it is returned on confirm. */
  reasonLabel?: string;
}

export type ConfirmDialogResult = { confirmed: true; reason?: string } | undefined;

/**
 * Confirmation for actions that cannot be undone.
 *
 * Doubles as a reason prompt: rejecting a purchase request needs a justification,
 * and asking for it in the same step as the confirmation avoids a second dialog
 * for what the user experiences as one decision.
 */
@Component({
  selector: 'app-confirm-dialog',
  standalone: true,
  imports: [
    FormsModule,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h2 mat-dialog-title>{{ data.title }}</h2>

    <mat-dialog-content>
      <p class="confirm__message">{{ data.message }}</p>

      @if (data.reasonLabel) {
        <mat-form-field appearance="outline">
          <mat-label>{{ data.reasonLabel }}</mat-label>
          <textarea
            matInput
            rows="3"
            [(ngModel)]="reason"
            maxlength="500"
            cdkFocusInitial
          ></textarea>
        </mat-form-field>
      }
    </mat-dialog-content>

    <mat-dialog-actions align="end">
      <button mat-button (click)="dialogRef.close()">
        {{ data.cancelLabel ?? 'Cancel' }}
      </button>
      <button
        mat-flat-button
        [color]="data.destructive ? 'warn' : 'primary'"
        [disabled]="!isValid()"
        (click)="confirm()"
      >
        {{ data.confirmLabel ?? 'Confirm' }}
      </button>
    </mat-dialog-actions>
  `,
  styles: [`
    .confirm__message {
      margin-bottom: var(--dms-space-4);
      color: var(--dms-text-secondary);
      max-width: 44ch;
    }
  `]
})
export class ConfirmDialogComponent {
  readonly dialogRef = inject(MatDialogRef<ConfirmDialogComponent, ConfirmDialogResult>);
  readonly data = inject<ConfirmDialogData>(MAT_DIALOG_DATA);

  reason = '';

  /** Mirrors the server rule: a rejection reason must be at least 5 characters. */
  isValid(): boolean {
    return !this.data.reasonLabel || this.reason.trim().length >= 5;
  }

  confirm(): void {
    this.dialogRef.close({ confirmed: true, reason: this.reason.trim() || undefined });
  }
}
