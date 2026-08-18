import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';

import { CATEGORY_NAME_MAX_LENGTH, CreatePartCategory } from '../../../core/models/domain';
import { CategoryRow } from './category-list.component';

export interface CategoryDialogData {
  /** Pre-selected when adding beneath a specific category. */
  parentId?: string;
  parentName?: string;
  options: CategoryRow[];
}

/**
 * Adding a category.
 *
 * The parent list is the flattened tree, indented, so choosing a parent looks
 * like the hierarchy it will join rather than an alphabetical list of names that
 * happen to repeat — "Filters" may legitimately exist under both Engine and
 * Hydraulics, and the server scopes uniqueness to the parent for that reason.
 */
@Component({
  selector: 'app-category-dialog',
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
    <h2 mat-dialog-title>Add category</h2>

    <mat-dialog-content>
      <mat-form-field appearance="outline" class="category-dialog__field">
        <mat-label>Name</mat-label>
        <input matInput [formControl]="name" cdkFocusInitial autocomplete="off" />
        @if (name.touched && name.invalid) {
          <mat-error>Give the category a name of up to {{ maxNameLength }} characters.</mat-error>
        }
      </mat-form-field>

      <mat-form-field appearance="outline" class="category-dialog__field">
        <mat-label>Parent</mat-label>
        <mat-select [formControl]="parentId">
          <mat-option [value]="''">None — a top-level category</mat-option>
          @for (option of data.options; track option.id) {
            <mat-option [value]="option.id">
              <span [style.padding-left.px]="option.depth * 12">{{ option.name }}</span>
            </mat-option>
          }
        </mat-select>
        <mat-hint>The same name may be reused under a different parent.</mat-hint>
      </mat-form-field>
    </mat-dialog-content>

    <mat-dialog-actions align="end">
      <button mat-button (click)="dialogRef.close()">Cancel</button>
      <button mat-flat-button color="primary" [disabled]="name.invalid" (click)="save()">
        Add category
      </button>
    </mat-dialog-actions>
  `,
  styles: [`
    mat-dialog-content {
      min-width: min(430px, 76vw);
      padding-top: var(--dms-space-2);
    }

    .category-dialog__field {
      width: 100%;
    }
  `]
})
export class CategoryDialogComponent {
  private readonly formBuilder = inject(FormBuilder);

  readonly dialogRef = inject(MatDialogRef<CategoryDialogComponent, CreatePartCategory>);
  readonly data = inject<CategoryDialogData>(MAT_DIALOG_DATA);

  readonly maxNameLength = CATEGORY_NAME_MAX_LENGTH;

  readonly name = this.formBuilder.nonNullable.control('', [
    Validators.required,
    Validators.maxLength(CATEGORY_NAME_MAX_LENGTH)
  ]);

  readonly parentId = this.formBuilder.nonNullable.control(this.data.parentId ?? '');

  save(): void {
    if (this.name.invalid) {
      this.name.markAsTouched();
      return;
    }

    this.dialogRef.close({
      name: this.name.value.trim(),
      // Empty means top level. Sent as undefined so the field is omitted rather
      // than posted as an empty string the model binder would reject.
      parentCategoryId: this.parentId.value || undefined
    });
  }
}
