import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { DatePipe, Location } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTooltipModule } from '@angular/material/tooltip';
import { Observable } from 'rxjs';

import { AuthStateService } from '../../core/auth/auth-state.service';
import { ApiError } from '../../core/models/api-error';
import { FitTyre, TyreDetail, TyreStatus, isWarrantyExpired, tyreStatusTone } from '../../core/models/tyres';
import { UserRole } from '../../core/models/user-role';
import { NotificationService } from '../../core/services/notification.service';
import { TyreService } from '../../core/services/tyre.service';
import {
  ConfirmDialogComponent,
  ConfirmDialogData,
  ConfirmDialogResult
} from '../../shared/components/confirm-dialog/confirm-dialog.component';
import { EmptyStateComponent } from '../../shared/components/empty-state/empty-state.component';
import { StatusBadgeComponent } from '../../shared/components/status-badge/status-badge.component';
import { FitTyreDialogComponent, FitTyreDialogData } from './fit-tyre-dialog.component';

/**
 * One tyre and everywhere it has been.
 *
 * The available actions come from the tyre's status, which is the client half of
 * `TyreLifecycle`. The server is the authority — this only avoids offering a
 * button that is certain to fail, and says why when it withholds one.
 */
@Component({
  selector: 'app-tyre-detail',
  standalone: true,
  imports: [
    DatePipe,
    RouterLink,
    MatButtonModule,
    MatDialogModule,
    MatIconModule,
    MatProgressSpinnerModule,
    MatTooltipModule,
    EmptyStateComponent,
    StatusBadgeComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './tyre-detail.component.html',
  styleUrl: './tyre-detail.component.scss'
})
export class TyreDetailComponent {
  private readonly tyres = inject(TyreService);
  private readonly notifications = inject(NotificationService);
  private readonly dialog = inject(MatDialog);
  private readonly authState = inject(AuthStateService);
  private readonly location = inject(Location);

  /** Bound from the route via withComponentInputBinding(). */
  readonly id = input.required<string>();

  readonly tyre = signal<TyreDetail | null>(null);
  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);

  readonly tone = tyreStatusTone;

  private readonly canAct = computed(() =>
    this.authState.hasAnyRole([UserRole.Admin, UserRole.DepotManager])
  );

  readonly canFit = computed(
    () => this.canAct() && this.tyre()?.statusId === TyreStatus.InStock
  );

  readonly canRemove = computed(
    () => this.canAct() && this.tyre()?.statusId === TyreStatus.Fitted
  );

  readonly canScrap = computed(
    () => this.canAct() && this.tyre()?.statusId === TyreStatus.InStock
  );

  readonly warrantyExpired = computed(() => {
    const tyre = this.tyre();
    return tyre !== null && isWarrantyExpired(tyre);
  });

  /** Explains an absent action rather than leaving the panel bare. */
  readonly blockedReason = computed(() => {
    const tyre = this.tyre();

    if (!tyre) {
      return null;
    }

    if (tyre.statusId === TyreStatus.Scrapped) {
      return 'This tyre has been scrapped. Its history is kept, but it cannot be fitted again.';
    }

    return this.canAct()
      ? null
      : 'Only a depot manager can fit or remove a tyre.';
  });

  constructor() {
    // input.required is resolved by the time the first effect runs; loading here
    // keeps the fetch tied to the id rather than to a separate route subscription.
    queueMicrotask(() => this.load());
  }

  goBack(): void {
    this.location.back();
  }

  fit(): void {
    const tyre = this.tyre();

    if (!tyre) {
      return;
    }

    this.dialog
      .open<FitTyreDialogComponent, FitTyreDialogData, FitTyre>(FitTyreDialogComponent, {
        data: { tyreNumber: tyre.tyreNumber },
        width: '520px',
        autoFocus: 'dialog'
      })
      .afterClosed()
      .subscribe(fitting => {
        if (fitting) {
          this.run(this.tyres.fit(tyre.id, fitting), 'Tyre fitted.');
        }
      });
  }

  remove(): void {
    this.confirmThen(
      {
        title: 'Take this tyre off?',
        message: 'It goes back into stock at its depot and can be fitted again.',
        confirmLabel: 'Remove'
      },
      () => this.tyres.remove(this.id(), { scrap: false }),
      'Tyre removed and returned to stock.'
    );
  }

  removeAndScrap(): void {
    this.confirmThen(
      {
        title: 'Take off and scrap?',
        message:
          'The tyre comes off the vehicle and is scrapped. Scrapping is final — ' +
          'the record is kept so the vehicle history stays intact, but the tyre ' +
          'cannot be fitted again.',
        confirmLabel: 'Remove and scrap',
        destructive: true
      },
      () => this.tyres.remove(this.id(), { scrap: true }),
      'Tyre removed and scrapped.'
    );
  }

  scrap(): void {
    this.confirmThen(
      {
        title: 'Scrap this tyre?',
        message: 'Scrapping is final. The record is kept, but the tyre cannot be fitted again.',
        confirmLabel: 'Scrap',
        destructive: true
      },
      () => this.tyres.scrap(this.id()),
      'Tyre scrapped.'
    );
  }

  private confirmThen(
    data: ConfirmDialogData,
    action: () => Observable<void>,
    successMessage: string
  ): void {
    this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, ConfirmDialogResult>(
        ConfirmDialogComponent,
        { data, width: '440px', autoFocus: 'dialog' }
      )
      .afterClosed()
      .subscribe(result => {
        if (result?.confirmed) {
          this.run(action(), successMessage);
        }
      });
  }

  private run(action: Observable<unknown>, successMessage: string): void {
    this.busy.set(true);

    action.subscribe({
      next: () => {
        this.notifications.success(successMessage);
        this.busy.set(false);
        // Reload rather than patch: a fitting may have moved a second tyre back
        // into stock, and guessing at that would drift from the server.
        this.load();
      },
      error: (err: ApiError) => {
        this.notifications.error(err);
        this.busy.set(false);
      }
    });
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.tyres.getById(this.id()).subscribe({
      next: tyre => {
        this.tyre.set(tyre);
        this.loading.set(false);
      },
      error: (err: ApiError) => {
        this.error.set(err.message);
        this.loading.set(false);
      }
    });
  }
}
