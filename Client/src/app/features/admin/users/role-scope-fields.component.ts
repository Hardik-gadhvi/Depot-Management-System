import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, input } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ReactiveFormsModule, Validators } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatSelectModule } from '@angular/material/select';

import { Role, RoleScope } from '../../../core/models/admin';
import { Depot, Division } from '../../../core/models/domain';
import {
  RoleAssignmentGroup,
  applyScopeRules,
  showsDepot,
  showsDivision
} from './role-assignment.form';

/**
 * "Which role, and over what?" — the one form fragment shared by creating a user
 * and granting an extra role to an existing one.
 *
 * The fields on screen follow the role's scope, which arrives from the server on
 * `/api/roles`. That is the point of sharing it: an administrator is never asked
 * for a division that the role cannot be limited to, and the two screens cannot
 * disagree about what a role needs.
 */
@Component({
  selector: 'app-role-scope-fields',
  standalone: true,
  imports: [ReactiveFormsModule, MatFormFieldModule, MatIconModule, MatSelectModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="scope-fields" [formGroup]="form()">

      <mat-form-field appearance="outline">
        <mat-label>Role</mat-label>
        <mat-select formControlName="roleId">
          @for (role of roles(); track role.id) {
            <mat-option [value]="role.id">{{ role.name }}</mat-option>
          }
        </mat-select>
        @if (form().controls.roleId.touched && form().controls.roleId.invalid) {
          <mat-error>Choose the role this account should hold.</mat-error>
        }
      </mat-form-field>

      @if (showsDivision()) {
        <mat-form-field appearance="outline">
          <mat-label>Division</mat-label>
          <mat-select formControlName="divisionId" (selectionChange)="onDivisionChange()">
            @if (!form().controls.divisionId.hasValidator(required)) {
              <mat-option [value]="''">Any division</mat-option>
            }
            @for (division of divisions(); track division.id) {
              <mat-option [value]="division.id">{{ division.name }}</mat-option>
            }
          </mat-select>
          @if (form().controls.divisionId.touched && form().controls.divisionId.invalid) {
            <mat-error>A division manager works for one division.</mat-error>
          } @else if (showsDepot()) {
            <mat-hint>Narrows the depot list.</mat-hint>
          }
        </mat-form-field>
      }

      @if (showsDepot()) {
        <mat-form-field appearance="outline">
          <mat-label>Depot</mat-label>
          <mat-select formControlName="depotId">
            @for (depot of availableDepots(); track depot.id) {
              <mat-option [value]="depot.id">{{ depot.name }} ({{ depot.code }})</mat-option>
            }
          </mat-select>
          @if (form().controls.depotId.touched && form().controls.depotId.invalid) {
            <mat-error>A depot manager works at one depot.</mat-error>
          }
        </mat-form-field>
      }

      @if (scopeNote(); as note) {
        <p class="scope-fields__note">
          <mat-icon>info</mat-icon>
          <span>{{ note }}</span>
        </p>
      }

    </div>
  `,
  styles: [`
    :host { display: block; }

    .scope-fields {
      display: flex;
      flex-wrap: wrap;
      gap: var(--dms-space-3);
      // Top-aligned: only one of these fields carries a hint, so without this
      // they stretch to the tallest and the inputs stop lining up.
      align-items: flex-start;
    }

    .scope-fields mat-form-field {
      flex: 1 1 220px;
      min-width: 200px;
    }

    .scope-fields__note {
      flex: 1 1 100%;
      display: flex;
      align-items: flex-start;
      gap: var(--dms-space-2);
      margin-top: calc(var(--dms-space-2) * -1);

      color: var(--dms-text-secondary);
      font-size: var(--dms-text-xs);

      .mat-icon {
        flex-shrink: 0;
        width: 16px;
        height: 16px;
        font-size: 16px;
        color: var(--dms-text-tertiary);
      }
    }
  `]
})
export class RoleScopeFieldsComponent implements OnInit {
  private readonly destroyRef = inject(DestroyRef);

  /** Exposed so the template can tell a required division from a filtering one. */
  protected readonly required = Validators.required;

  readonly form = input.required<RoleAssignmentGroup>();
  readonly roles = input.required<Role[]>();
  readonly divisions = input.required<Division[]>();
  readonly depots = input.required<Depot[]>();

  ngOnInit(): void {
    // Changing the role changes what the form must ask for, so the validators are
    // rewritten rather than declared once — a required depot left over from the
    // previous choice would make an otherwise valid form unsubmittable.
    this.form()
      .controls.roleId.valueChanges.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => applyScopeRules(this.form(), this.selectedRole()));

    applyScopeRules(this.form(), this.selectedRole());
  }

  showsDivision(): boolean {
    return showsDivision(this.selectedRole());
  }

  showsDepot(): boolean {
    return showsDepot(this.selectedRole());
  }

  /** Depots in the chosen division, or all of them while no division is chosen. */
  availableDepots(): Depot[] {
    const divisionId = this.form().controls.divisionId.value;
    return divisionId ? this.depots().filter(d => d.divisionId === divisionId) : this.depots();
  }

  /** A depot from the previous division would silently contradict the new one. */
  onDivisionChange(): void {
    const depotId = this.form().controls.depotId.value;

    if (depotId && !this.availableDepots().some(depot => depot.id === depotId)) {
      this.form().controls.depotId.setValue('');
    }
  }

  /** Says why a field the administrator might expect is not being asked for. */
  scopeNote(): string | null {
    const role = this.selectedRole();

    if (!role) {
      return null;
    }

    switch (role.scope) {
      case RoleScope.Global:
        return `${role.name} carries authority across the whole organisation, so it is not tied to a division or depot.`;
      case RoleScope.Division:
        return `${role.name} acts across every depot in the division.`;
      case RoleScope.Depot:
        return 'The division is taken from the depot.';
      default:
        return null;
    }
  }

  private selectedRole(): Role | undefined {
    const roleId = this.form().controls.roleId.value;
    return this.roles().find(role => role.id === roleId);
  }
}
