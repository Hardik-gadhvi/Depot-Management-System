import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';

import { FitTyre } from '../../core/models/tyres';

export interface FitTyreDialogData {
  tyreNumber: string;
}

/**
 * Fitting a tyre to a vehicle.
 *
 * The note about swapping is not decoration: if that wheel already carries a
 * tyre, this one request takes it off and records the replacement. Someone who
 * did not expect that would be surprised by a second tyre changing status.
 */
@Component({
  selector: 'app-fit-tyre-dialog',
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
    <h2 mat-dialog-title>Fit {{ data.tyreNumber }}</h2>

    <mat-dialog-content>
      <form [formGroup]="form" class="fit__form">
        <mat-form-field appearance="outline">
          <mat-label>Vehicle registration</mat-label>
          <input matInput formControlName="vehicleRegistration" cdkFocusInitial autocomplete="off" />
          @if (form.controls.vehicleRegistration.touched && form.controls.vehicleRegistration.invalid) {
            <mat-error>The vehicle this tyre is going on.</mat-error>
          } @else {
            <mat-hint>Spaces and casing are ignored.</mat-hint>
          }
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Wheel position</mat-label>
          <input matInput formControlName="position" autocomplete="off" placeholder="FRONT-LEFT" />
          <mat-hint>However your depot labels wheels.</mat-hint>
        </mat-form-field>

        <mat-form-field appearance="outline" class="fit__wide">
          <mat-label>Fitted on</mat-label>
          <input matInput type="date" formControlName="installedAt" />
        </mat-form-field>
      </form>

      <p class="fit__note">
        <mat-icon>swap_horiz</mat-icon>
        <span>
          If that wheel already carries a tyre, it comes off in the same step and is
          recorded as the one this replaced.
        </span>
      </p>
    </mat-dialog-content>

    <mat-dialog-actions align="end">
      <button mat-button (click)="dialogRef.close()">Cancel</button>
      <button mat-flat-button color="primary" [disabled]="form.invalid" (click)="save()">
        Fit tyre
      </button>
    </mat-dialog-actions>
  `,
  styles: [`
    mat-dialog-content {
      min-width: min(460px, 78vw);
      padding-top: var(--dms-space-2);
    }

    .fit__form {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: var(--dms-space-3);
      // Both fields on the first row carry hints of different lengths.
      align-items: start;
    }

    .fit__wide {
      grid-column: 1 / -1;
      max-width: 220px;
    }

    .fit__note {
      display: flex;
      align-items: flex-start;
      gap: var(--dms-space-2);
      margin-top: var(--dms-space-2);
      padding: var(--dms-space-3);
      border-radius: var(--dms-radius-md);

      background-color: var(--dms-info-bg);
      border: 1px solid var(--dms-info-border);
      color: var(--dms-text-secondary);
      font-size: var(--dms-text-xs);

      .mat-icon {
        flex-shrink: 0;
        width: 18px;
        height: 18px;
        font-size: 18px;
        color: var(--dms-info);
      }
    }
  `]
})
export class FitTyreDialogComponent {
  private readonly formBuilder = inject(FormBuilder);

  readonly dialogRef = inject(MatDialogRef<FitTyreDialogComponent, FitTyre>);
  readonly data = inject<FitTyreDialogData>(MAT_DIALOG_DATA);

  readonly form = this.formBuilder.nonNullable.group({
    vehicleRegistration: ['', [Validators.required, Validators.maxLength(20)]],
    position: ['', [Validators.required, Validators.maxLength(20)]],
    installedAt: [new Date().toISOString().slice(0, 10)]
  });

  save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const value = this.form.getRawValue();

    this.dialogRef.close({
      vehicleRegistration: value.vehicleRegistration,
      position: value.position,
      installedAt: value.installedAt || undefined
    });
  }
}
