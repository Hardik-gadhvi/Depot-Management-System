import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatTabsModule } from '@angular/material/tabs';
import { MatTooltipModule } from '@angular/material/tooltip';
import { forkJoin } from 'rxjs';

import { AuthStateService } from '../../core/auth/auth-state.service';
import { ApiError } from '../../core/models/api-error';
import { Depot } from '../../core/models/domain';
import {
  ACCEPTED_PHOTO_TYPES,
  MAX_PHOTO_BYTES,
  PAGE_SIZE_OPTIONS,
  Preferences,
  Profile,
  ThemePreference
} from '../../core/models/profile';
import { InventoryService } from '../../core/services/inventory.service';
import { NotificationService } from '../../core/services/notification.service';
import { ProfileService } from '../../core/services/profile.service';
import { ThemeService } from '../../core/services/theme.service';
import { EmptyStateComponent } from '../../shared/components/empty-state/empty-state.component';

/**
 * The signed-in user's own account.
 *
 * Three tabs because there are three different kinds of change here, and they
 * are not interchangeable: details need nothing proved, security costs a
 * password, and preferences change nothing about the account at all. Putting
 * them on one form would mean one save button doing three jobs with three
 * different failure modes.
 */
@Component({
  selector: 'app-profile',
  standalone: true,
  imports: [
    DatePipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSelectModule,
    MatTabsModule,
    MatTooltipModule,
    EmptyStateComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './profile.component.html',
  styleUrl: './profile.component.scss'
})
export class ProfileComponent {
  private readonly formBuilder = inject(FormBuilder);
  private readonly profiles = inject(ProfileService);
  private readonly inventory = inject(InventoryService);
  private readonly notifications = inject(NotificationService);
  private readonly authState = inject(AuthStateService);
  private readonly theme = inject(ThemeService);
  private readonly router = inject(Router);

  readonly profile = signal<Profile | null>(null);
  readonly depots = signal<Depot[]>([]);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);

  readonly savingDetails = signal(false);
  readonly savingEmail = signal(false);
  readonly savingPassword = signal(false);
  readonly savingPreferences = signal(false);
  readonly uploading = signal(false);

  readonly photoUrl = this.profiles.photoUrl;
  readonly acceptedTypes = ACCEPTED_PHOTO_TYPES;
  readonly pageSizes = PAGE_SIZE_OPTIONS;
  readonly maxPhotoMb = MAX_PHOTO_BYTES / (1024 * 1024);
  readonly minimumPasswordLength = 10;

  readonly initials = this.authState.initials;

  readonly themes: { value: ThemePreference; label: string; hint: string }[] = [
    { value: 'light', label: 'Light', hint: 'Always light' },
    { value: 'dark', label: 'Dark', hint: 'Always dark' },
    { value: 'system', label: 'System', hint: 'Follows your operating system' }
  ];

  readonly details = this.formBuilder.nonNullable.group({
    userName: ['', [Validators.required, Validators.maxLength(100)]],
    phoneNumber: ['', Validators.maxLength(30)]
  });

  readonly emailForm = this.formBuilder.nonNullable.group({
    newEmail: ['', [Validators.required, Validators.email, Validators.maxLength(150)]],
    currentPassword: ['', Validators.required]
  });

  readonly passwordForm = this.formBuilder.nonNullable.group({
    currentPassword: ['', Validators.required],
    newPassword: [
      '',
      [
        Validators.required,
        Validators.minLength(this.minimumPasswordLength),
        Validators.maxLength(128),
        Validators.pattern(/^(?=.*[A-Z])(?=.*[a-z])(?=.*\d).+$/)
      ]
    ]
  });

  readonly preferencesForm = this.formBuilder.nonNullable.group({
    theme: ['system' as ThemePreference, Validators.required],
    defaultDepotId: [''],
    defaultPageSize: [20]
  });

  readonly passwordVisible = signal(false);

  readonly roleSummary = computed(() => this.profile()?.roles.join(', ') || 'No role');

  /**
   * Bound from ?tab= via withComponentInputBinding(), so the Preferences entry in
   * the account menu lands on the right tab instead of the first one — and so a
   * tab is linkable at all.
   */
  readonly tab = input<string>('');

  readonly selectedTab = computed(() => {
    switch (this.tab()) {
      case 'security': return 1;
      case 'preferences': return 2;
      default: return 0;
    }
  });

  constructor() {
    forkJoin({
      profile: this.profiles.get(),
      preferences: this.profiles.getPreferences(),
      depots: this.inventory.getDepots()
    }).subscribe({
      next: ({ profile, preferences, depots }) => {
        this.profile.set(profile);
        this.depots.set(depots);

        this.details.patchValue({
          userName: profile.userName,
          phoneNumber: profile.phoneNumber ?? ''
        });

        this.emailForm.controls.newEmail.setValue(profile.email);

        this.preferencesForm.patchValue({
          theme: preferences.theme,
          defaultDepotId: preferences.defaultDepotId ?? '',
          defaultPageSize: preferences.defaultPageSize
        });

        if (profile.hasPhoto) {
          this.profiles.loadPhoto(profile.id, profile.photoVersion);
        }

        this.loading.set(false);
      },
      error: (err: ApiError) => {
        this.error.set(err.message);
        this.loading.set(false);
      }
    });
  }

  togglePassword(): void {
    this.passwordVisible.update(visible => !visible);
  }

  onPhotoSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];

    // Clearing the input matters: picking the same file twice in a row fires no
    // change event otherwise, so a failed upload could not be retried.
    input.value = '';

    if (!file) {
      return;
    }

    // Checked here as well as on the server, purely so the user is told before
    // spending the upload rather than after.
    if (file.size > MAX_PHOTO_BYTES) {
      this.notifications.error(`That image is larger than ${this.maxPhotoMb} MB.`);
      return;
    }

    this.uploading.set(true);

    this.profiles.uploadPhoto(file).subscribe({
      next: () => {
        this.notifications.success('Photo updated.');
        this.uploading.set(false);
        this.reloadPhoto();
      },
      error: (err: ApiError) => {
        this.notifications.error(err);
        this.uploading.set(false);
      }
    });
  }

  removePhoto(): void {
    this.profiles.removePhoto().subscribe({
      next: () => this.notifications.success('Photo removed.'),
      error: (err: ApiError) => this.notifications.error(err)
    });
  }

  saveDetails(): void {
    if (this.details.invalid || this.savingDetails()) {
      this.details.markAllAsTouched();
      return;
    }

    this.savingDetails.set(true);
    const value = this.details.getRawValue();

    this.profiles.update({
      userName: value.userName,
      phoneNumber: value.phoneNumber || null
    }).subscribe({
      next: () => {
        this.notifications.success('Profile updated.');
        this.savingDetails.set(false);

        // The header reads the name from the token's claims, which still hold the
        // old one. Patching the local copy keeps the two from disagreeing until
        // the next refresh.
        const user = this.authState.user();
        if (user) {
          this.authState.user.set({ ...user, userName: value.userName });
        }
      },
      error: (err: ApiError) => {
        this.notifications.error(err);
        this.savingDetails.set(false);
      }
    });
  }

  saveEmail(): void {
    if (this.emailForm.invalid || this.savingEmail()) {
      this.emailForm.markAllAsTouched();
      return;
    }

    this.savingEmail.set(true);

    this.profiles.changeEmail(this.emailForm.getRawValue()).subscribe({
      next: () => {
        this.notifications.success('Email updated. Use it the next time you sign in.');
        this.emailForm.controls.currentPassword.reset();
        this.savingEmail.set(false);
      },
      error: (err: ApiError) => {
        this.notifications.error(err);
        this.savingEmail.set(false);
      }
    });
  }

  savePassword(): void {
    if (this.passwordForm.invalid || this.savingPassword()) {
      this.passwordForm.markAllAsTouched();
      return;
    }

    this.savingPassword.set(true);

    this.profiles.changePassword(this.passwordForm.getRawValue()).subscribe({
      next: () => {
        // Every session ended, including this one — the token in memory is now
        // backed by nothing. Going to sign-in is the honest next step rather than
        // leaving the user on a page whose next request will fail.
        this.notifications.success('Password changed. Sign in again with the new one.');
        this.authState.clear();
        this.router.navigate(['/auth/login']);
      },
      error: (err: ApiError) => {
        this.notifications.error(err);
        this.savingPassword.set(false);
      }
    });
  }

  savePreferences(): void {
    if (this.savingPreferences()) {
      return;
    }

    this.savingPreferences.set(true);
    const value = this.preferencesForm.getRawValue();

    this.profiles.savePreferences({
      theme: value.theme,
      defaultDepotId: value.defaultDepotId || null,
      defaultPageSize: value.defaultPageSize
    }).subscribe({
      next: saved => {
        // Applied from what came back, not from what was sent: the server clamps,
        // and showing the user the value it actually kept avoids a form that
        // claims a setting nobody stored.
        this.theme.setPreference(saved.theme);
        this.preferencesForm.patchValue({
          theme: saved.theme,
          defaultPageSize: saved.defaultPageSize
        }, { emitEvent: false });

        this.notifications.success('Preferences saved.');
        this.savingPreferences.set(false);
      },
      error: (err: ApiError) => {
        this.notifications.error(err);
        this.savingPreferences.set(false);
      }
    });
  }

  /** Re-reads the profile so the photo version — and therefore the cache key — moves on. */
  private reloadPhoto(): void {
    this.profiles.get().subscribe({
      next: profile => {
        this.profile.set(profile);

        if (profile.hasPhoto) {
          this.profiles.loadPhoto(profile.id, profile.photoVersion);
        }
      },
      error: () => undefined
    });
  }
}
