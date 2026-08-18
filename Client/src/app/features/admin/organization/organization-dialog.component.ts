import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import {
  MAT_DIALOG_DATA,
  MatDialogModule,
  MatDialogRef
} from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';

import {
  CreateDepot,
  CreateDivision,
  ORGANIZATION_CODE_MAX_LENGTH,
  ORGANIZATION_CODE_PATTERN,
  ORGANIZATION_NAME_MAX_LENGTH
} from '../../../core/models/admin';
import { Division } from '../../../core/models/domain';

export interface OrganizationDialogData {
  kind: 'division' | 'depot';
  /** Depots only. Empty for a division. */
  divisions?: Division[];
  /** Depots only: preselects the division the list is currently filtered to. */
  divisionId?: string;
}

export type OrganizationDialogResult = CreateDivision | CreateDepot | undefined;

/**
 * Creating a division or a depot.
 *
 * One dialog for both because they are the same form with one extra field: a
 * code, a name, and — for a depot — the division it belongs to. Splitting it in
 * two would duplicate the code rules, which is exactly the thing that drifts.
 *
 * A dialog rather than a page: both lists are short and unpaged, so the
 * administrator can see the new row appear in the context they were already in.
 */
@Component({
  selector: 'app-organization-dialog',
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
    <h2 mat-dialog-title>{{ isDepot ? 'Add depot' : 'Add division' }}</h2>

    <mat-dialog-content>
      <form [formGroup]="form" class="org-form" novalidate>

        <mat-form-field appearance="outline" class="org-form__code">
          <mat-label>Code</mat-label>
          <input matInput formControlName="code" cdkFocusInitial autocomplete="off" />
          @if (form.controls.code.touched && form.controls.code.invalid) {
            <mat-error>Letters, numbers and hyphens only, up to {{ maxCodeLength }} characters.</mat-error>
          } @else {
            <mat-hint>Stored in upper case.</mat-hint>
          }
        </mat-form-field>

        <mat-form-field appearance="outline" class="org-form__name">
          <mat-label>Name</mat-label>
          <input matInput formControlName="name" autocomplete="off" />
          @if (form.controls.name.touched && form.controls.name.invalid) {
            <mat-error>Give it a name of up to {{ maxNameLength }} characters.</mat-error>
          }
        </mat-form-field>

        @if (isDepot) {
          <mat-form-field appearance="outline" class="org-form__division">
            <mat-label>Division</mat-label>
            <mat-select formControlName="divisionId">
              @for (division of data.divisions ?? []; track division.id) {
                <mat-option [value]="division.id">{{ division.name }} ({{ division.code }})</mat-option>
              }
            </mat-select>
            @if (form.controls.divisionId.touched && form.controls.divisionId.invalid) {
              <mat-error>A depot belongs to exactly one division.</mat-error>
            } @else {
              <mat-hint>Depot codes only need to be unique within their division.</mat-hint>
            }
          </mat-form-field>
        }

      </form>
    </mat-dialog-content>

    <mat-dialog-actions align="end">
      <button mat-button (click)="dialogRef.close()">Cancel</button>
      <button mat-flat-button color="primary" [disabled]="form.invalid" (click)="save()">
        {{ isDepot ? 'Add depot' : 'Add division' }}
      </button>
    </mat-dialog-actions>
  `,
  styles: [`
    .org-form {
      display: flex;
      flex-wrap: wrap;
      gap: var(--dms-space-3);
      min-width: min(460px, 76vw);
      padding-top: var(--dms-space-1);
    }

    .org-form__code {
      flex: 0 0 150px;
    }

    .org-form__name {
      flex: 1 1 220px;
      min-width: 200px;
    }

    .org-form__division {
      flex: 1 1 100%;
    }
  `]
})
export class OrganizationDialogComponent {
  private readonly formBuilder = inject(FormBuilder);

  readonly dialogRef =
    inject(MatDialogRef<OrganizationDialogComponent, OrganizationDialogResult>);
  readonly data = inject<OrganizationDialogData>(MAT_DIALOG_DATA);

  readonly maxCodeLength = ORGANIZATION_CODE_MAX_LENGTH;
  readonly maxNameLength = ORGANIZATION_NAME_MAX_LENGTH;

  readonly isDepot = this.data.kind === 'depot';

  readonly form = this.formBuilder.nonNullable.group({
    code: [
      '',
      [
        Validators.required,
        Validators.maxLength(ORGANIZATION_CODE_MAX_LENGTH),
        Validators.pattern(ORGANIZATION_CODE_PATTERN)
      ]
    ],
    name: ['', [Validators.required, Validators.maxLength(ORGANIZATION_NAME_MAX_LENGTH)]],
    // Present for both, required only for a depot — a division has no parent to
    // choose, and a required control on a field that is never rendered would
    // make the form permanently unsubmittable.
    divisionId: [
      this.data.divisionId ?? '',
      this.data.kind === 'depot' ? [Validators.required] : []
    ]
  });

  save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const { code, name, divisionId } = this.form.getRawValue();

    this.dialogRef.close(
      this.isDepot
        ? { code: code.trim(), name: name.trim(), divisionId }
        : { code: code.trim(), name: name.trim() }
    );
  }
}
