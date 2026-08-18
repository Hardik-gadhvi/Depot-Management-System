import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';

import { Depot } from '../../core/models/domain';
import { CreateTyre } from '../../core/models/tyres';

export interface TyreDialogData {
  depots: Depot[];
}

/**
 * Adding a tyre to stock.
 *
 * No status field: a new tyre is in stock, and every other state is reached by
 * doing something to it. Offering a dropdown here would let someone register a
 * tyre as already fitted to nothing.
 */
@Component({
  selector: 'app-tyre-dialog',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h2 mat-dialog-title>Add tyre</h2>

    <mat-dialog-content>
      <form [formGroup]="form" class="tyre-dialog__form">
        <mat-form-field appearance="outline" class="tyre-dialog__wide">
          <mat-label>Tyre number</mat-label>
          <input matInput formControlName="tyreNumber" cdkFocusInitial autocomplete="off" />
          @if (form.controls.tyreNumber.touched && form.controls.tyreNumber.invalid) {
            <mat-error>The number stamped on the tyre. It must be unique.</mat-error>
          } @else {
            <mat-hint>Stored in upper case, so casing will not create a duplicate.</mat-hint>
          }
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Size</mat-label>
          <input matInput formControlName="size" autocomplete="off" placeholder="295/80 R22.5" />
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Category</mat-label>
          <input matInput formControlName="category" autocomplete="off" placeholder="Drive" />
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Warranty till</mat-label>
          <input matInput type="date" formControlName="warrantyTill" />
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Depot</mat-label>
          <mat-select formControlName="depotId">
            @for (depot of data.depots; track depot.id) {
              <mat-option [value]="depot.id">{{ depot.name }} ({{ depot.code }})</mat-option>
            }
          </mat-select>
        </mat-form-field>
      </form>
    </mat-dialog-content>

    <mat-dialog-actions align="end">
      <button mat-button (click)="dialogRef.close()">Cancel</button>
      <button mat-flat-button color="primary" [disabled]="form.invalid" (click)="save()">
        Add tyre
      </button>
    </mat-dialog-actions>
  `,
  styles: [`
    mat-dialog-content {
      min-width: min(470px, 78vw);
      padding-top: var(--dms-space-2);
    }

    .tyre-dialog__form {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: var(--dms-space-3);
      // The tyre-number field carries a hint and its row neighbour does not, so
      // the cells are told to size to their own content rather than stretch.
      align-items: start;
    }

    .tyre-dialog__wide {
      grid-column: 1 / -1;
    }
  `]
})
export class TyreDialogComponent {
  private readonly formBuilder = inject(FormBuilder);

  readonly dialogRef = inject(MatDialogRef<TyreDialogComponent, CreateTyre>);
  readonly data = inject<TyreDialogData>(MAT_DIALOG_DATA);

  readonly form = this.formBuilder.nonNullable.group({
    tyreNumber: ['', [Validators.required, Validators.maxLength(50)]],
    size: ['', [Validators.required, Validators.maxLength(50)]],
    category: ['', [Validators.required, Validators.maxLength(50)]],
    warrantyTill: [defaultWarranty(), Validators.required],
    // Pre-selected when there is only one to choose, which is the depot
    // manager's case every time.
    depotId: [this.data.depots.length === 1 ? this.data.depots[0]!.id : '', Validators.required]
  });

  save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.dialogRef.close(this.form.getRawValue());
  }
}

/** Two years out — the common case, and still editable. */
function defaultWarranty(): string {
  const date = new Date();
  date.setFullYear(date.getFullYear() + 2);

  return date.toISOString().slice(0, 10);
}
