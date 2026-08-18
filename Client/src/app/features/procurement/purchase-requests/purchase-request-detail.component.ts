import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { DatePipe, DecimalPipe, Location } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { Observable } from 'rxjs';

import { AuthStateService } from '../../../core/auth/auth-state.service';
import { ApiError } from '../../../core/models/api-error';
import { PurchaseRequestStatus, purchaseRequestStatusTone } from '../../../core/models/domain';
import { UserRole } from '../../../core/models/user-role';
import { PurchaseRequestDetail } from '../../../core/models/procurement';
import { NotificationService } from '../../../core/services/notification.service';
import { PurchaseRequestService } from '../../../core/services/purchase-request.service';
import {
  ConfirmDialogComponent,
  ConfirmDialogData,
  ConfirmDialogResult
} from '../../../shared/components/confirm-dialog/confirm-dialog.component';
import { EmptyStateComponent } from '../../../shared/components/empty-state/empty-state.component';
import { StatusBadgeComponent } from '../../../shared/components/status-badge/status-badge.component';

@Component({
  selector: 'app-purchase-request-detail',
  standalone: true,
  imports: [
    DatePipe,
    DecimalPipe,
    RouterLink,
    MatButtonModule,
    MatDialogModule,
    MatIconModule,
    MatProgressSpinnerModule,
    EmptyStateComponent,
    StatusBadgeComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './purchase-request-detail.component.html',
  styleUrl: './purchase-request-detail.component.scss'
})
export class PurchaseRequestDetailComponent {
  private readonly service = inject(PurchaseRequestService);
  private readonly notifications = inject(NotificationService);
  private readonly dialog = inject(MatDialog);
  private readonly authState = inject(AuthStateService);
  private readonly location = inject(Location);
  private readonly router = inject(Router);

  /** Bound from the route via withComponentInputBinding(). */
  readonly id = input.required<string>();

  readonly request = signal<PurchaseRequestDetail | null>(null);
  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);

  readonly tone = purchaseRequestStatusTone;

  // Two conditions must both hold for an action to be offered: the domain says
  // the transition is legal (allowedTransitions, straight from the server), and
  // the user holds a role that may perform it. Neither is a security control —
  // the API re-checks both — but showing a button that always fails is worse
  // than not showing it.
  private readonly allows = (transition: string) =>
    computed(() => this.request()?.allowedTransitions.includes(transition) ?? false);

  readonly canSubmit = computed(
    () => this.allows('Submitted')() && this.isDepotSide() && this.isOwnRequest()
  );

  readonly canCancel = computed(
    () => this.allows('Cancelled')() && this.isDepotSide() && this.isOwnRequest()
  );

  readonly canDecide = computed(
    () =>
      this.allows('Approved')() &&
      this.authState.hasAnyRole([UserRole.Admin, UserRole.DivisionManager]) &&
      !this.isOwnRequest()
  );

  /**
   * An approved request is the entry point to raising an order, so the action
   * belongs here rather than only on the orders list — this is where the user
   * already is when the approval lands.
   */
  readonly canRaiseOrder = computed(
    () =>
      this.request()?.statusId === PurchaseRequestStatus.Approved &&
      this.authState.hasAnyRole([UserRole.Admin, UserRole.DivisionManager])
  );

  /** Explains a disabled decision panel rather than leaving it unexplained. */
  readonly decisionBlockedReason = computed(() => {
    const request = this.request();

    if (!request || request.statusId !== PurchaseRequestStatus.Submitted) {
      return null;
    }

    if (this.isOwnRequest()) {
      return 'You raised this request, so it must be decided by someone else.';
    }

    if (!this.authState.hasAnyRole([UserRole.Admin, UserRole.DivisionManager])) {
      return 'Only a division manager can approve or reject a request.';
    }

    return null;
  });

  readonly totalQuantity = computed(() =>
    this.request()?.items.reduce((sum, item) => sum + item.quantity, 0) ?? 0
  );

  constructor() {
    // input.required is resolved by the time the first effect runs; loading here
    // keeps the fetch tied to the id rather than to a separate route subscription.
    queueMicrotask(() => this.load());
  }

  goBack(): void {
    this.location.back();
  }

  submit(): void {
    this.confirmThen(
      {
        title: 'Submit for approval?',
        message: 'The request will be sent to the division and can no longer be edited.',
        confirmLabel: 'Submit'
      },
      () => this.service.submit(this.id()),
      'Request submitted for approval.'
    );
  }

  approve(): void {
    this.confirmThen(
      {
        title: 'Approve this request?',
        message: 'Approving allows a purchase order to be raised against it. This cannot be undone.',
        confirmLabel: 'Approve'
      },
      () => this.service.approve(this.id()),
      'Request approved.'
    );
  }

  reject(): void {
    this.confirmThen(
      {
        title: 'Reject this request?',
        message: 'Rejection is final. The depot will need to raise a new request.',
        confirmLabel: 'Reject',
        destructive: true,
        reasonLabel: 'Reason for rejection'
      },
      reason => this.service.reject(this.id(), reason!),
      'Request rejected.'
    );
  }

  cancel(): void {
    this.confirmThen(
      {
        title: 'Cancel this request?',
        message: 'The request will be withdrawn. This cannot be undone.',
        confirmLabel: 'Cancel request',
        destructive: true
      },
      () => this.service.cancel(this.id()),
      'Request cancelled.'
    );
  }

  private isOwnRequest(): boolean {
    return this.request()?.requestedByUserId === this.authState.user()?.id;
  }

  private isDepotSide(): boolean {
    return this.authState.hasAnyRole([UserRole.Admin, UserRole.DepotManager]);
  }

  private confirmThen(
    data: ConfirmDialogData,
    action: (reason?: string) => Observable<void>,
    successMessage: string
  ): void {
    this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData, ConfirmDialogResult>(
        ConfirmDialogComponent,
        { data, width: '440px', autoFocus: 'dialog' }
      )
      .afterClosed()
      .subscribe(result => {
        if (!result?.confirmed) {
          return;
        }

        this.busy.set(true);

        action(result.reason).subscribe({
          next: () => {
            this.notifications.success(successMessage);
            this.busy.set(false);
            // Reload rather than patch: the server decides the new status and
            // which transitions are now legal, and guessing would drift.
            this.load();
          },
          error: (err: ApiError) => {
            this.notifications.error(err);
            this.busy.set(false);
          }
        });
      });
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);

    this.service.getById(this.id()).subscribe({
      next: detail => {
        this.request.set(detail);
        this.loading.set(false);
      },
      error: (err: ApiError) => {
        this.error.set(err.message);
        this.loading.set(false);
      }
    });
  }
}
