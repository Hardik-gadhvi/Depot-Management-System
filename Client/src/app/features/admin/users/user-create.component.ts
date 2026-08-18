import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { forkJoin } from 'rxjs';

import { Role } from '../../../core/models/admin';
import { ApiError } from '../../../core/models/api-error';
import { Depot, Division } from '../../../core/models/domain';
import { AdminService } from '../../../core/services/admin.service';
import { InventoryService } from '../../../core/services/inventory.service';
import { NotificationService } from '../../../core/services/notification.service';
import { RoleScopeFieldsComponent } from './role-scope-fields.component';
import { createRoleAssignmentGroup, toAssignRole } from './role-assignment.form';

/**
 * Creating an account.
 *
 * The role is part of this form, not a follow-up step, because the server will
 * not create an account without one — sign-in needs an active role mapping, and
 * an account that cannot sign in is not a useful thing to have made.
 */
@Component({
  selector: 'app-user-create',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    RoleScopeFieldsComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './user-create.component.html',
  styleUrl: './user-create.component.scss'
})
export class UserCreateComponent {
  private readonly formBuilder = inject(FormBuilder);
  private readonly admin = inject(AdminService);
  private readonly inventory = inject(InventoryService);
  private readonly notifications = inject(NotificationService);
  private readonly router = inject(Router);

  readonly roles = signal<Role[]>([]);
  readonly divisions = signal<Division[]>([]);
  readonly depots = signal<Depot[]>([]);
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly passwordVisible = signal(false);

  /** Mirrors the server's rule so the requirement is stated before it is failed. */
  readonly minimumPasswordLength = 10;

  readonly form = this.formBuilder.nonNullable.group({
    userName: ['', [Validators.required, Validators.maxLength(100)]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(150)]],
    password: [
      '',
      [
        Validators.required,
        Validators.minLength(this.minimumPasswordLength),
        Validators.maxLength(128),
        // Same three classes the server checks. Stated as one pattern so the
        // message can name every missing piece at once.
        Validators.pattern(/^(?=.*[A-Z])(?=.*[a-z])(?=.*\d).+$/)
      ]
    ],
    assignment: createRoleAssignmentGroup(this.formBuilder)
  });

  constructor() {
    // All three lists are needed before the role fields can mean anything, so
    // they load together rather than the form rendering half-populated.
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
        this.loading.set(false);
      }
    });
  }

  togglePassword(): void {
    this.passwordVisible.update(visible => !visible);
  }

  save(): void {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    const value = this.form.getRawValue();

    this.admin
      .createUser({
        userName: value.userName,
        email: value.email,
        password: value.password,
        assignment: toAssignRole(value.assignment)
      })
      .subscribe({
        next: result => {
          this.notifications.success('User created. They can sign in with the password you set.');
          this.router.navigate(['/admin/users', result.userId]);
        },
        error: (err: ApiError) => {
          this.notifications.error(err);
          this.saving.set(false);
        }
      });
  }
}
