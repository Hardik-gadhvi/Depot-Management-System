import { Injectable, inject } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';

import { ApiError } from '../models/api-error';

/**
 * The single place a message is shown to the user.
 *
 * Centralised so tone and duration are consistent, and so an API failure is
 * rendered from the `ApiError` contract — including the traceId on unexpected
 * errors, which is what makes a user's report actionable.
 */
@Injectable({ providedIn: 'root' })
export class NotificationService {
  private readonly snackBar = inject(MatSnackBar);

  success(message: string): void {
    this.snackBar.open(message, 'Dismiss', {
      duration: 4000,
      panelClass: 'dms-snack--success',
      horizontalPosition: 'end',
      verticalPosition: 'bottom'
    });
  }

  info(message: string): void {
    this.snackBar.open(message, 'Dismiss', {
      duration: 4000,
      horizontalPosition: 'end',
      verticalPosition: 'bottom'
    });
  }

  /**
   * Errors stay until dismissed — a validation message that vanishes after four
   * seconds is worse than no message, because the user cannot re-read it.
   */
  error(error: ApiError | string): void {
    const message = typeof error === 'string' ? error : this.describe(error);

    this.snackBar.open(message, 'Dismiss', {
      panelClass: 'dms-snack--error',
      horizontalPosition: 'end',
      verticalPosition: 'bottom'
    });
  }

  private describe(error: ApiError): string {
    // Field-level detail is more useful than the summary line when present.
    if (error.errors?.length) {
      return error.errors.length === 1
        ? error.errors[0]!
        : `${error.message} (${error.errors.length} problems)`;
    }

    return error.traceId
      ? `${error.message} — reference ${error.traceId}`
      : error.message;
  }
}
